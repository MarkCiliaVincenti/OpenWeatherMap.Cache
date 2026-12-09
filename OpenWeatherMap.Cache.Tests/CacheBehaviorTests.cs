// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using OpenWeatherMap.Cache.Models;
using Xunit;
using static OpenWeatherMap.Cache.Enums;

namespace OpenWeatherMap.Cache.Tests;

public sealed class CacheBehaviorTests
{
    private static readonly Location TestLocation = new(48.6371, -122.1237);

    [Theory]
    [InlineData(false, FetchMode.AlwaysUseLastFetchedValue)]
    [InlineData(false, FetchMode.AlwaysUseLastMeasured)]
    [InlineData(false, FetchMode.AlwaysUseLastMeasuredButExtendCache)]
    [InlineData(true, FetchMode.AlwaysUseLastFetchedValue)]
    [InlineData(true, FetchMode.AlwaysUseLastMeasured)]
    [InlineData(true, FetchMode.AlwaysUseLastMeasuredButExtendCache)]
    public async Task OlderMeasurementsFollowFetchMode(bool asynchronous, FetchMode mode)
    {
        var requests = 0;
        var olderJson = WeatherApiStub.WeatherJson.Replace("1700000000", "1699999999", StringComparison.Ordinal);
        using var cache = WeatherApiStub.CreateCache(
            apiCachePeriod: -1,
            fetchMode: mode,
            send: (_, _) => WeatherApiStub.Respond(++requests == 1 ? WeatherApiStub.WeatherJson : olderJson));

        var first = await ReadAsync(cache, TestLocation, asynchronous);
        await Task.Delay(20, TestContext.Current.CancellationToken);
        var second = await ReadAsync(cache, TestLocation, asynchronous);

        Assert.Equal(2, requests);
        Assert.True(second.IsSuccessful);
        Assert.True(second.ApiRequestMade);
        Assert.False(second.IsFromCache);
        var expectedTime = mode == FetchMode.AlwaysUseLastFetchedValue ? first.MeasuredTime.AddSeconds(-1) : first.MeasuredTime;
        Assert.Equal(expectedTime, second.MeasuredTime);
        if (mode == FetchMode.AlwaysUseLastMeasured)
        {
            Assert.Equal(first.FetchedTime, second.FetchedTime);
        }
        else
        {
            Assert.True(second.FetchedTime > first.FetchedTime);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefreshFailureFallsBackOnlyWhileACachedReadingIsAvailable(bool asynchronous)
    {
        var requests = 0;
        using var cache = WeatherApiStub.CreateCache(
            apiCachePeriod: -1,
            send: (_, _) => ++requests == 1
                ? WeatherApiStub.Respond(WeatherApiStub.WeatherJson)
                : WeatherApiStub.Respond("{}", HttpStatusCode.ServiceUnavailable));

        var first = await ReadAsync(cache, TestLocation, asynchronous);
        var fallback = await ReadAsync(cache, TestLocation, asynchronous);
        var failure = await ReadAsync(cache, new Location(0, 0), asynchronous);

        Assert.Equal(3, requests);
        Assert.True(first.IsSuccessful);
        Assert.True(fallback.IsSuccessful);
        Assert.True(fallback.IsFromCache);
        Assert.False(fallback.ApiRequestMade);
        Assert.Equal(first, fallback);
        Assert.False(failure.IsSuccessful);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, Assert.IsType<HttpRequestException>(failure.Exception.InnerException).StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidJsonReturnsADeserializationFailure(bool asynchronous)
    {
        using var cache = WeatherApiStub.CreateCache(send: (_, _) => WeatherApiStub.Respond("{"));
        var result = await ReadAsync(cache, TestLocation, asynchronous);

        Assert.False(result.IsSuccessful);
        Assert.IsAssignableFrom<JsonException>(result.Exception.InnerException);
        Assert.Contains("Could not deserialize JSON content", result.Exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoggingFailureReturnsAnError(bool asynchronous)
    {
        var missingFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        using var cache = WeatherApiStub.CreateCache(logPath: missingFolder);
        var result = await ReadAsync(cache, TestLocation, asynchronous);

        Assert.False(result.IsSuccessful);
        Assert.IsType<DirectoryNotFoundException>(result.Exception.InnerException);
    }

    [Fact]
    public void SynchronousRequestTimeoutReturnsAnError()
    {
        using var cache = WeatherApiStub.CreateCache(timeout: 50, send: WaitForCancellationAsync);
        var result = cache.GetReadings(TestLocation);

        Assert.False(result.IsSuccessful);
        Assert.IsAssignableFrom<OperationCanceledException>(result.Exception.InnerException);
        Assert.Contains("Request timed out", result.Exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AsynchronousRequestPreservesCallerCancellation()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var cache = WeatherApiStub.CreateCache(send: (request, token) =>
        {
            started.SetResult();
            return WaitForCancellationAsync(request, token);
        });

        var pending = cache.GetReadingsAsync(TestLocation, cancellation.Token).AsTask();
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        var exception = await Assert.ThrowsAsync<OperationCanceledException>(() => pending);
        Assert.Equal(cancellation.Token, exception.CancellationToken);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(false, "[]")]
    [InlineData(true, "[]")]
    public async Task MissingConditionsProduceAnEmptyWeatherArray(bool asynchronous, string weather)
    {
        var json = weather == null ? "{}" : "{\"weather\":" + weather + "}";
        using var cache = WeatherApiStub.CreateCache(send: (_, _) => WeatherApiStub.Respond(json));
        var result = await ReadAsync(cache, TestLocation, asynchronous);

        Assert.True(result.IsSuccessful);
        Assert.Empty(result.Weather);
        Assert.Null(result.SeaLevelPressure);
        Assert.Null(result.GroundLevelPressure);
        Assert.Null(result.WindGust);
        Assert.Null(result.RainfallLastHour);
        Assert.Null(result.SnowfallLastHour);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CityWithoutCountryOmitsTheCountrySeparator(bool asynchronous)
    {
        using var cache = WeatherApiStub.CreateCache(send: (request, _) =>
        {
            Assert.Contains("?q=new+york&appid=test-key&cache=1", request.RequestUri.Query, StringComparison.Ordinal);
            return WeatherApiStub.Respond(WeatherApiStub.WeatherJson);
        });

        var result = await ReadAsync(cache, new City("New York"), asynchronous);
        Assert.True(result.IsSuccessful);
        Assert.Equal("Test City", result.CityName);
    }

    [Fact]
    public void CacheCanBeDisposedTwice()
    {
        using var cache = WeatherApiStub.CreateCache();
        cache.Dispose();
    }

    private static ValueTask<Readings> ReadAsync<T>(OpenWeatherMapCache cache, T query, bool asynchronous)
        where T : ILocationQuery => asynchronous
            ? cache.GetReadingsAsync(query, TestContext.Current.CancellationToken)
            : ValueTask.FromResult(cache.GetReadings(query));

    private static async Task<HttpResponseMessage> WaitForCancellationAsync(HttpRequestMessage request, CancellationToken token)
    {
        await Task.Delay(Timeout.Infinite, token);
        throw new InvalidOperationException("The delay should have been canceled.");
    }
}
