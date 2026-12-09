// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using AsyncKeyedLock;
using Microsoft.Extensions.Caching.Memory;
using OpenWeatherMap.Cache.Constants;
using OpenWeatherMap.Cache.Models;
using OpenWeatherMap.Cache.Services;
using static OpenWeatherMap.Cache.Enums;

namespace OpenWeatherMap.Cache;

/// <summary>
/// Interface for <see cref="OpenWeatherMapCache"/>.
/// </summary>
public interface IOpenWeatherMapCache : IDisposable
{
    /// <inheritdoc cref="OpenWeatherMapCache.GetReadingsAsync"/>
    ValueTask<Readings> GetReadingsAsync<T>(T locationQuery, CancellationToken cancellationToken = default)
        where T : ILocationQuery;

    /// <inheritdoc cref="OpenWeatherMapCache.GetReadings"/>
    Readings GetReadings<T>(T locationQuery)
        where T : ILocationQuery;
}

/// <summary>
/// Class for OpenWeatherMapCache.
/// </summary>
public sealed class OpenWeatherMapCache : IOpenWeatherMapCache
{
    private const string BASEWEATHERURI = "https://api.openweathermap.org/data/2.5/weather";
    private readonly MemoryCache _memoryCache = new(new MemoryCacheOptions());
    private readonly AsyncKeyedLocker<ILocationQuery> _asyncKeyedLocker = new();
    private readonly NumberFormatInfo _numberFormatInfo = new() { NumberDecimalSeparator = "_" };
    private readonly HttpClientService _httpClientService;
    private readonly string _apiKey;
    private readonly int _apiCachePeriod;
    private readonly FetchMode _fetchMode;
    private readonly int _resiliencyPeriod;
    private readonly int _timeout;
    private readonly string _logPath;
    private readonly bool _loggingEnabled;
    private long _cacheBusterCounter;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenWeatherMapCache"/> class.
    /// </summary>
    /// <param name="apiKey">The unique API key obtained from OpenWeatherMap.</param>
    /// <param name="apiCachePeriod">The number of milliseconds to cache for.</param>
    /// <param name="fetchMode">The mode of operation. Defaults to <see cref="FetchMode.AlwaysUseLastMeasuredButExtendCache"/>.</param>
    /// <param name="resiliencyPeriod">The number of milliseconds to keep on using cache values if API is unavailable. Defaults to <see cref="OpenWeatherMapCacheDefaults.DefaultResiliencyPeriod"/>.</param>
    /// <param name="timeout">The number of milliseconds for the <see cref="WebRequest"/> timeout. Defaults to <see cref="OpenWeatherMapCacheDefaults.DefaultTimeout"/>.</param>
    /// <param name="logPath">Logs the latest result for a given location to file. Defaults to null (disabled).</param>
    public OpenWeatherMapCache(string apiKey, int apiCachePeriod, FetchMode fetchMode = FetchMode.AlwaysUseLastMeasuredButExtendCache, int resiliencyPeriod = OpenWeatherMapCacheDefaults.DefaultResiliencyPeriod, int timeout = OpenWeatherMapCacheDefaults.DefaultTimeout, string logPath = null)
        : this(new DefaultHttpClientFactory(timeout), apiKey, apiCachePeriod, fetchMode, resiliencyPeriod, timeout, logPath)
    {
    }

    internal OpenWeatherMapCache(IHttpClientFactory httpClientFactory, string apiKey, int apiCachePeriod, FetchMode fetchMode, int resiliencyPeriod, int timeout, string logPath)
    {
        _httpClientService = new HttpClientService(httpClientFactory);
        _apiKey = apiKey;
        _apiCachePeriod = apiCachePeriod;
        _fetchMode = fetchMode;
        _resiliencyPeriod = resiliencyPeriod;
        _timeout = timeout;
        _logPath = logPath;
        _loggingEnabled = !string.IsNullOrEmpty(logPath);
    }

    private static bool IsWithinPeriod(DateTime utcNow, DateTime fetchedTime, int periodMilliseconds) => utcNow <= fetchedTime.AddMilliseconds(periodMilliseconds);

    private MemoryCacheEntryOptions CreateCacheEntryOptions(DateTime fetchedTime)
        => new() { AbsoluteExpiration = fetchedTime.AddMilliseconds(_resiliencyPeriod) };

    private string GetNextCacheBuster() => Interlocked.Increment(ref _cacheBusterCounter).ToString(CultureInfo.InvariantCulture);

    private string BuildWeatherUri(Location location) =>
        $"{BASEWEATHERURI}?lat={location.Latitude.ToString(CultureInfo.InvariantCulture)}&lon={location.Longitude.ToString(CultureInfo.InvariantCulture)}&appid={_apiKey}&cache={GetNextCacheBuster()}";

    private string BuildWeatherUri(ZipCode zipCode) =>
        $"{BASEWEATHERURI}?zip={HttpUtility.UrlEncode(zipCode.Zip)},{HttpUtility.UrlEncode(zipCode.CountryCode)}&appid={_apiKey}&cache={GetNextCacheBuster()}";

    private string BuildWeatherUri(City city)
    {
        var countryPart = string.IsNullOrEmpty(city.CountryCode) ? string.Empty : $",{HttpUtility.UrlEncode(city.CountryCode)}";
        return $"{BASEWEATHERURI}?q={HttpUtility.UrlEncode(city.CityName)}{countryPart}&appid={_apiKey}&cache={GetNextCacheBuster()}";
    }

    private ApiWeatherResult GetApiWeatherResultFromUri(string logFileName, string uri, int timeout)
    {
        using var cts = new CancellationTokenSource(timeout);

        try
        {
            using var response = _httpClientService.SendAsync(uri, HttpCompletionOption.ResponseHeadersRead, cts.Token).GetAwaiter().GetResult();
            response.EnsureSuccessStatusCode();

            var content = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

            if (_loggingEnabled)
            {
                File.WriteAllText(Path.Combine(_logPath, logFileName), content);
            }

            return JsonSerializer.Deserialize(content, ApiWeatherResultJsonContext.Default.ApiWeatherResult);
        }
        catch (HttpRequestException hre)
        {
            throw new OpenWeatherMapCacheException($"HTTP request failed: {hre.Message}", hre);
        }
        catch (OperationCanceledException ex) when (cts.IsCancellationRequested)
        {
            throw new OpenWeatherMapCacheException("Request timed out", ex);
        }
        catch (JsonException ex)
        {
            throw new OpenWeatherMapCacheException("Could not deserialize JSON content", ex);
        }
        catch (Exception ex)
        {
            throw new OpenWeatherMapCacheException(ex.Message, ex);
        }
    }

    private async ValueTask<ApiWeatherResult> GetApiWeatherResultFromUriAsync(string logFileName, string uri, int timeout, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);

        try
        {
            using var response = await _httpClientService.SendAsync(uri, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

#if NET5_0_OR_GREATER
            using var stream = await response.Content.ReadAsStreamAsync(cts.Token).ConfigureAwait(false);
#else
            using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
#endif

            if (_loggingEnabled)
            {
                using var streamReader = new StreamReader(stream);
#if NET7_0_OR_GREATER
                var content = await streamReader.ReadToEndAsync(cts.Token).ConfigureAwait(false);
#else
                var content = await streamReader.ReadToEndAsync().ConfigureAwait(false);
#endif
#if NETSTANDARD2_0
                File.WriteAllText(Path.Combine(_logPath, logFileName), content);
#else
                await File.WriteAllTextAsync(Path.Combine(_logPath, logFileName), content, cts.Token).ConfigureAwait(false);
#endif
                return JsonSerializer.Deserialize(content, ApiWeatherResultJsonContext.Default.ApiWeatherResult);
            }

            return await JsonSerializer.DeserializeAsync(stream, ApiWeatherResultJsonContext.Default.ApiWeatherResult, cts.Token).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new OpenWeatherMapCacheException("HTTP request failed: " + ex.Message, ex);
        }
        catch (OperationCanceledException ex) when (cts.IsCancellationRequested)
        {
            throw new OperationCanceledException("Request was canceled", ex, cancellationToken);
        }
        catch (JsonException ex)
        {
            throw new OpenWeatherMapCacheException("Could not deserialize JSON content", ex);
        }
        catch (Exception ex)
        {
            throw new OpenWeatherMapCacheException("Unexpected error: " + ex.Message, ex);
        }
    }

    private ApiWeatherResult GetApiWeatherResultFromUri(Location location, string uri, int timeout) =>
        GetApiWeatherResultFromUri($"{location.Latitude.ToString(_numberFormatInfo)}-{location.Longitude.ToString(_numberFormatInfo)}.json", uri, timeout);

    private ValueTask<ApiWeatherResult> GetApiWeatherResultFromUriAsync(Location location, string uri, int timeout, CancellationToken cancellationToken) =>
        GetApiWeatherResultFromUriAsync($"{location.Latitude.ToString(_numberFormatInfo)}-{location.Longitude.ToString(_numberFormatInfo)}.json", uri, timeout, cancellationToken);

    private ApiWeatherResult GetApiWeatherResultFromUri(ZipCode zipCode, string uri, int timeout) =>
        GetApiWeatherResultFromUri($"{zipCode.Zip}-{zipCode.CountryCode}.json", uri, timeout);

    private ValueTask<ApiWeatherResult> GetApiWeatherResultFromUriAsync(ZipCode zipCode, string uri, int timeout, CancellationToken cancellationToken) =>
        GetApiWeatherResultFromUriAsync($"{zipCode.Zip}-{zipCode.CountryCode}.json", uri, timeout, cancellationToken);

    private ApiWeatherResult GetApiWeatherResultFromUri(City city, string uri, int timeout) =>
        GetApiWeatherResultFromUri($"{city.CityName}-{city.CountryCode}.json", uri, timeout);

    private ValueTask<ApiWeatherResult> GetApiWeatherResultFromUriAsync(City city, string uri, int timeout, CancellationToken cancellationToken) =>
        GetApiWeatherResultFromUriAsync($"{city.CityName}-{city.CountryCode}.json", uri, timeout, cancellationToken);

    private ApiWeatherResult GetApiWeatherResultFromLocationQuery<T>(T locationQuery)
        where T : ILocationQuery =>
        locationQuery switch
        {
            Location location => GetApiWeatherResultFromUri(location, BuildWeatherUri(location), _timeout),
            ZipCode zipCode => GetApiWeatherResultFromUri(zipCode, BuildWeatherUri(zipCode), _timeout),
            City city => GetApiWeatherResultFromUri(city, BuildWeatherUri(city), _timeout),
            _ => throw new ArgumentException("Unsupported type provided", nameof(locationQuery))
        };

    private ValueTask<ApiWeatherResult> GetApiWeatherResultFromLocationQueryAsync<T>(T locationQuery, CancellationToken cancellationToken)
        where T : ILocationQuery =>
        locationQuery switch
        {
            Location location => GetApiWeatherResultFromUriAsync(location, BuildWeatherUri(location), _timeout, cancellationToken),
            ZipCode zipCode => GetApiWeatherResultFromUriAsync(zipCode, BuildWeatherUri(zipCode), _timeout, cancellationToken),
            City city => GetApiWeatherResultFromUriAsync(city, BuildWeatherUri(city), _timeout, cancellationToken),
            _ => throw new ArgumentException("Unsupported type provided", nameof(locationQuery))
        };

    /// <summary>
    /// Attempts to get the readings for the provided <see cref="Location"/>, <see cref="ZipCode"/> or <see cref="City"/>.
    /// </summary>
    /// <typeparam name="T">The type of location query. Must implement <see cref="ILocationQuery"/>.</typeparam>
    /// <param name="locationQuery">The <see cref="Location"/>, <see cref="ZipCode"/> or <see cref="City"/> for which to get the readings.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns>A <see cref="Readings"/> object for the provided location, or the default value if the operation failed (<see cref="Readings.IsSuccessful"/> = false).</returns>
    public async ValueTask<Readings> GetReadingsAsync<T>(T locationQuery, CancellationToken cancellationToken = default)
        where T : ILocationQuery
    {
        using var _ = await _asyncKeyedLocker.LockAsync(locationQuery, cancellationToken, false).ConfigureAwait(false);
        var dateTime = DateTime.UtcNow;
        var found = _memoryCache.TryGetValue(locationQuery, out Readings apiCache);

        if (found && IsWithinPeriod(dateTime, apiCache.FetchedTime, _apiCachePeriod))
        {
            apiCache.IsFromCache = true;
            apiCache.ApiRequestMade = false;
            return apiCache;
        }

        try
        {
            var apiWeatherResult = await GetApiWeatherResultFromLocationQueryAsync(locationQuery, cancellationToken).ConfigureAwait(false);
            var newValue = new Readings(apiWeatherResult) { ApiRequestMade = true };

            if (!found || !apiCache.IsSuccessful || _fetchMode == FetchMode.AlwaysUseLastFetchedValue || newValue.MeasuredTime >= apiCache.MeasuredTime)
            {
                _memoryCache.Set(locationQuery, newValue, CreateCacheEntryOptions(newValue.FetchedTime));
                return newValue;
            }
            else
            {
                if (_fetchMode == FetchMode.AlwaysUseLastMeasuredButExtendCache)
                {
                    apiCache.FetchedTime = newValue.FetchedTime;
                    _memoryCache.Set(locationQuery, apiCache, CreateCacheEntryOptions(apiCache.FetchedTime));
                }

                apiCache.IsFromCache = false;
                apiCache.ApiRequestMade = true;
                return apiCache;
            }
        }
        catch (OpenWeatherMapCacheException exception)
        {
            if (found && apiCache.IsSuccessful && IsWithinPeriod(dateTime, apiCache.FetchedTime, _resiliencyPeriod))
            {
                apiCache.IsFromCache = true;
                apiCache.ApiRequestMade = false;
                return apiCache;
            }

            return new Readings(exception);
        }
    }

    /// <summary>
    /// Attempts to get the readings for the provided <see cref="Location"/>, <see cref="ZipCode"/> or <see cref="City"/> by calling GetReadingsAsync synchronously (not ideal).
    /// </summary>
    /// <typeparam name="T">The type of location query. Must implement <see cref="ILocationQuery"/>.</typeparam>
    /// <param name="locationQuery">The <see cref="Location"/>, <see cref="ZipCode"/> or <see cref="City"/> for which to get the readings.</param>
    /// <returns>A <see cref="Readings"/> object for the provided location, or the default value if the operation failed (<see cref="Readings.IsSuccessful"/> = false).</returns>
    public Readings GetReadings<T>(T locationQuery)
        where T : ILocationQuery
    {
        using var _ = _asyncKeyedLocker.Lock(locationQuery);
        var dateTime = DateTime.UtcNow;
        var found = _memoryCache.TryGetValue(locationQuery, out Readings apiCache);

        if (found && IsWithinPeriod(dateTime, apiCache.FetchedTime, _apiCachePeriod))
        {
            apiCache.IsFromCache = true;
            apiCache.ApiRequestMade = false;
            return apiCache;
        }

        try
        {
            var apiWeatherResult = GetApiWeatherResultFromLocationQuery(locationQuery);
            var newValue = new Readings(apiWeatherResult) { ApiRequestMade = true };

            if (!found || !apiCache.IsSuccessful || _fetchMode == FetchMode.AlwaysUseLastFetchedValue || newValue.MeasuredTime >= apiCache.MeasuredTime)
            {
                _memoryCache.Set(locationQuery, newValue, CreateCacheEntryOptions(newValue.FetchedTime));
                return newValue;
            }
            else
            {
                if (_fetchMode == FetchMode.AlwaysUseLastMeasuredButExtendCache)
                {
                    apiCache.FetchedTime = newValue.FetchedTime;
                    _memoryCache.Set(locationQuery, apiCache, CreateCacheEntryOptions(apiCache.FetchedTime));
                }

                apiCache.IsFromCache = false;
                apiCache.ApiRequestMade = true;
                return apiCache;
            }
        }
        catch (OpenWeatherMapCacheException exception)
        {
            if (found && apiCache.IsSuccessful && IsWithinPeriod(dateTime, apiCache.FetchedTime, _resiliencyPeriod))
            {
                apiCache.IsFromCache = true;
                apiCache.ApiRequestMade = false;
                return apiCache;
            }

            return new Readings(exception);
        }
    }

    /// <summary>
    /// Disposes the <see cref="OpenWeatherMapCache"/> instance.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _memoryCache.Dispose();
        _asyncKeyedLocker.Dispose();
        _httpClientService.Dispose();
        _disposed = true;
    }
}
