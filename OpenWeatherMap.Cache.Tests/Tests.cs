// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenWeatherMap.Cache.Extensions;
using OpenWeatherMap.Cache.Models;
using Xunit;

namespace OpenWeatherMap.Cache.Tests;

public class Tests
{
    private readonly string _apiKey;

    public Tests()
    {
        var config = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json")
            .AddUserSecrets<Tests>()
            .Build();
        _apiKey = config["apiKey"];

        if (string.IsNullOrWhiteSpace(_apiKey) || _apiKey == "[API Key]")
        {
            throw new ArgumentNullException("apiKey", "OpenWeather API key not successfully set.");
        }
    }

    [Fact]
    public async Task TestConcurrency()
    {
        int apiCachePeriod = 3_000;
        int concurrency = 100;
        int tries = 5;

        using var openWeatherMapCache = new OpenWeatherMapCache(_apiKey, apiCachePeriod);
        int totalFromCache = 0;
        int totalFromAPI = 0;
        int totalSuccessful = 0;

        ParallelQuery<Task> tasks;

        for (int i = 1; i <= tries; i++)
        {
            tasks = Enumerable.Range(0, concurrency)
                .Select(i =>
                {
                    var location = new Models.Location(48.6371, -122.1237);
                    var readings = openWeatherMapCache.GetReadings(location);
                    if (readings.IsSuccessful)
                    {
                        Interlocked.Increment(ref totalSuccessful);
                    }

                    if (readings.IsFromCache)
                    {
                        Interlocked.Increment(ref totalFromCache);
                    }
                    else
                    {
                        Interlocked.Increment(ref totalFromAPI);
                    }

                    return Task.CompletedTask;
                }).ToList().AsParallel();
            await Task.WhenAll(tasks);

            Assert.Equal(concurrency * i, totalSuccessful);
            Assert.Equal((concurrency - 1) * i, totalFromCache);
            Assert.Equal(i, totalFromAPI);

            if (i < tries)
            {
                await Task.Delay(apiCachePeriod + 1, TestContext.Current.CancellationToken);
            }
        }
    }

    [Fact]
    public async Task TestConcurrencyAsync()
    {
        int apiCachePeriod = 3_000;
        int concurrency = 100;
        int tries = 5;

        using var openWeatherMapCache = new OpenWeatherMapCache(_apiKey, apiCachePeriod);
        int totalFromCache = 0;
        int totalFromAPI = 0;
        int totalSuccessful = 0;

        ParallelQuery<Task> tasks;

        for (int i = 1; i <= tries; i++)
        {
            tasks = Enumerable.Range(0, concurrency)
                .Select(async (i) =>
                {
                    var location = new Models.Location(48.6371, -122.1237);
                    var readings = await openWeatherMapCache.GetReadingsAsync(location);
                    if (readings.IsSuccessful)
                    {
                        Interlocked.Increment(ref totalSuccessful);
                    }

                    if (readings.IsFromCache)
                    {
                        Interlocked.Increment(ref totalFromCache);
                    }
                    else
                    {
                        Interlocked.Increment(ref totalFromAPI);
                    }
                }).ToList().AsParallel();
            await Task.WhenAll(tasks);

            Assert.Equal(concurrency * i, totalSuccessful);
            Assert.Equal((concurrency - 1) * i, totalFromCache);
            Assert.Equal(i, totalFromAPI);

            if (i < tries)
            {
                await Task.Delay(apiCachePeriod + 1, TestContext.Current.CancellationToken);
            }
        }
    }

    [Fact]
    public async Task GetReadingsAsync_ShouldReturnSuccessfulReading_WhenNotCached()
    {
        var location = new Location(37.7749, -122.4194);
        using var cache = new OpenWeatherMapCache(_apiKey, 1_000);

        var result = await cache.GetReadingsAsync(location, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccessful);
        Assert.True(result.ApiRequestMade);
        Assert.False(result.IsFromCache);
    }

    [Fact]
    public void GetReadings_ShouldReturnFromCache_WhenWithinCachePeriod()
    {
        var location = new Location(40.7128, -74.0060);
        using var cache = new OpenWeatherMapCache(_apiKey, 10_000);

        var first = cache.GetReadings(location);
        var second = cache.GetReadings(location);

        Assert.True(first.IsSuccessful);
        Assert.True(second.IsFromCache);
        Assert.False(second.ApiRequestMade);
    }

    [Fact]
    public async Task GetReadingsAsync_ShouldThrowArgumentException_WhenInvalidLocationQuery()
    {
        using var cache = new OpenWeatherMapCache(_apiKey, 1000);
        await Assert.ThrowsAsync<ArgumentException>(async () => await cache.GetReadingsAsync(new InvalidQuery(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetReadingsAsync_ShouldLogResponse_WhenLogPathIsSet()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);

        using var cache = new OpenWeatherMapCache(_apiKey, 1000, logPath: tempDir);
        var location = new Location(48.8566, 2.3522);

        _ = await cache.GetReadingsAsync(location, TestContext.Current.CancellationToken);

        var expectedFile = Path.Combine(tempDir, $"{location.Latitude.ToString(CultureInfo.InvariantCulture).Replace('.', '_')}-{location.Longitude.ToString(CultureInfo.InvariantCulture).Replace('.', '_')}.json");
        Assert.True(File.Exists(expectedFile));

        // Cleanup
        Directory.Delete(tempDir, true);
    }

    [Fact]
    public void GetReadings_ShouldLogResponse_WhenLogPathIsSet()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);

        using var cache = new OpenWeatherMapCache(_apiKey, 1000, logPath: tempDir);
        var location = new Location(48.8566, 2.3522);

        _ = cache.GetReadings(location);

        var expectedFile = Path.Combine(tempDir, $"{location.Latitude.ToString(CultureInfo.InvariantCulture).Replace('.', '_')}-{location.Longitude.ToString(CultureInfo.InvariantCulture).Replace('.', '_')}.json");
        Assert.True(File.Exists(expectedFile));

        // Cleanup
        Directory.Delete(tempDir, true);
    }

    [Fact]
    public void GetReadings_SynchronousMethod_ReturnsValidReading()
    {
        using var cache = new OpenWeatherMapCache(_apiKey, apiCachePeriod: 1000);
        var location = new Location(48.6371, -122.1237);

        var reading = cache.GetReadings(location);

        Assert.True(reading.IsSuccessful);
        Assert.False(reading.IsFromCache);
    }

    [Fact]
    public async Task GetReadingsAsync_ZipCodeQuery_ReturnsValidReading()
    {
        using var cache = new OpenWeatherMapCache(_apiKey, apiCachePeriod: 1000);
        var zipCode = new ZipCode("90210", "US");

        var reading = await cache.GetReadingsAsync(zipCode, TestContext.Current.CancellationToken);

        Assert.True(reading.IsSuccessful);
        Assert.False(reading.IsFromCache);
    }

    [Fact]
    public async Task GetReadingsAsync_CityQuery_ReturnsValidReading()
    {
        using var cache = new OpenWeatherMapCache(_apiKey, apiCachePeriod: 1000);
        var city = new City("Beverly Hills", "US");

        var reading = await cache.GetReadingsAsync(city, TestContext.Current.CancellationToken);

        Assert.True(reading.IsSuccessful);
        Assert.False(reading.IsFromCache);
    }

    [Fact]
    public void GetReadings_ZipCodeQuery_ReturnsValidReading()
    {
        using var cache = new OpenWeatherMapCache(_apiKey, apiCachePeriod: 1000);
        var zipCode = new ZipCode("90210", "US");

        var reading = cache.GetReadings(zipCode);

        Assert.True(reading.IsSuccessful);
        Assert.False(reading.IsFromCache);
    }

    [Fact]
    public void GetReadings_CityQuery_ReturnsValidReading()
    {
        using var cache = new OpenWeatherMapCache(_apiKey, apiCachePeriod: 1000);
        var city = new City("Beverly Hills", "US");

        var reading = cache.GetReadings(city);

        Assert.True(reading.IsSuccessful);
        Assert.False(reading.IsFromCache);
    }

    [Fact]
    [SuppressMessage("CodeQuality", "CA1508:Avoid dead conditional code", Justification = "Test")]
    [SuppressMessage("CodeQuality", "IDE0079:Remove unnecessary suppression", Justification = "Test")]
    public void LocationMatches()
    {
        var location1 = new Location(48.6371, -122.1237);
        var location2 = new Location(48.6371, -122.1237);
        var location3 = new Location(37.7749, -122.4194);
        Assert.Equal(location1.GetHashCode(), location2.GetHashCode());
        Assert.True(location1.Equals(location2));
        Assert.True(location1.Equals((object)location2));
        Assert.False(location1.Equals(location3));
        Assert.False(location1.Equals(null));
        Assert.False(location1.Equals(new object()));
    }

    [Fact]
    [SuppressMessage("CodeQuality", "CA1508:Avoid dead conditional code", Justification = "Test")]
    [SuppressMessage("CodeQuality", "IDE0079:Remove unnecessary suppression", Justification = "Test")]
    public void ZipCodeMatches()
    {
        var location1 = new ZipCode("90210", "US");
        var location2 = new ZipCode("90210", "US");
        var location3 = new ZipCode("90211", "US");
        Assert.Equal(location1.GetHashCode(), location2.GetHashCode());
        Assert.True(location1.Equals(location2));
        Assert.True(location1.Equals((object)location2));
        Assert.False(location1.Equals(location3));
        Assert.False(location1.Equals(null));
        Assert.False(location1.Equals(new object()));
    }

    [Fact]
    [SuppressMessage("CodeQuality", "CA1508:Avoid dead conditional code", Justification = "Test")]
    [SuppressMessage("CodeQuality", "IDE0079:Remove unnecessary suppression", Justification = "Test")]
    public void CityMatches()
    {
        var location1 = new City("Beverly Hills", "US");
        var location2 = new City("Beverly Hills", "US");
        var location3 = new City("Houston", "US");
        Assert.Equal(location1.GetHashCode(), location2.GetHashCode());
        Assert.True(location1.Equals(location2));
        Assert.True(location1.Equals((object)location2));
        Assert.False(location1.Equals(location3));
        Assert.False(location1.Equals(null));
        Assert.False(location1.Equals(new object()));
    }

    [Fact]
    public async Task ReadingsMatch()
    {
        using var cache = new OpenWeatherMapCache(_apiKey, apiCachePeriod: 1000, fetchMode: Enums.FetchMode.AlwaysUseLastFetchedValue);
        var zipCode = new ZipCode("90210", "US");

        var reading = await cache.GetReadingsAsync(zipCode, TestContext.Current.CancellationToken);
        var reading2 = cache.GetReadings(zipCode);

        Assert.Equal(reading.Weather.First().GetHashCode(), reading2.Weather.First().GetHashCode());
        Assert.True(reading.Weather.First().Equals(reading2.Weather.First()));
        Assert.True(reading.Weather.First().Equals((object)reading2.Weather.First()));
        Assert.False(reading.Weather.First().Equals(null));
        Assert.False(reading.Weather.First().Equals(new object()));

        Assert.Equal(reading.GetHashCode(), reading2.GetHashCode());
        Assert.True(reading.Equals(reading2));
        Assert.True(reading.Equals((object)reading2));

        await Task.Delay(1000, TestContext.Current.CancellationToken);
        reading2 = await cache.GetReadingsAsync(zipCode, TestContext.Current.CancellationToken);
        Assert.False(reading.Equals(reading2));

        Assert.False(reading.Equals(null));
        Assert.False(reading.Equals(new object()));
    }

    [Fact]
    public async Task CityReadingsMatch()
    {
        using var cache = new OpenWeatherMapCache(_apiKey, apiCachePeriod: 1000);
        var city = new City("Beverley Hills", "US");

        var reading = await cache.GetReadingsAsync(city, TestContext.Current.CancellationToken);
        var reading2 = cache.GetReadings(city);

        Assert.Equal(reading.Weather.First().GetHashCode(), reading2.Weather.First().GetHashCode());
        Assert.True(reading.Weather.First().Equals(reading2.Weather.First()));
        Assert.True(reading.Weather.First().Equals((object)reading2.Weather.First()));
        Assert.False(reading.Weather.First().Equals(null));
        Assert.False(reading.Weather.First().Equals(new object()));

        Assert.Equal(reading.GetHashCode(), reading2.GetHashCode());
        Assert.True(reading.Equals(reading2));
        Assert.True(reading.Equals((object)reading2));
        Assert.False(reading.Equals(null));
        Assert.False(reading.Equals(new object()));
    }

    [Fact]
    public void LocationLongitudeAndLatitude()
    {
        var longitude = 48.6371;
        var latitude = -122.1237;

        var location = new Location(latitude, longitude);
        Assert.Equal(latitude, location.Latitude);
        Assert.Equal(longitude, location.Longitude);

        location = new Location(0, 0);
        Assert.Equal(0, location.Latitude);
        Assert.Equal(0, location.Longitude);
        Assert.True(location.Equals(new Location(0, 0)));
        Assert.True(location.Equals((object)new Location(0, 0)));
    }

    [Fact]
    public void InvalidLocation()
    {
        var location = new Location(10_000_000, 10_000_000);
        using var cache = new OpenWeatherMapCache(_apiKey, apiCachePeriod: 1000);

        var reading = cache.GetReadings(location);
        Assert.False(reading.IsSuccessful);
        Assert.NotNull(reading.Exception.Message);
    }

    [Fact]
    public void AddOpenWeatherMapCache_DoesNotThrowException()
    {
        var services = new ServiceCollection();
        services.AddOpenWeatherMapCache(string.Empty, 1);
        var serviceProvider = services.BuildServiceProvider();
        var cache = serviceProvider.GetService<IOpenWeatherMapCache>();
        Assert.NotNull(cache);
    }

    [Fact]
    public void Unsupported_Inherited_ILocationQuery_ShouldThrowException()
    {
        using var cache = new OpenWeatherMapCache(_apiKey, apiCachePeriod: 1000);
        var invalidQuery = new InheritedInvalidQuery();
        Assert.Throws<ArgumentException>(() => cache.GetReadings(invalidQuery));
    }

    internal class InvalidQuery : ILocationQuery
    {
    }

    private class InheritedInvalidQuery : InvalidQuery
    {
    }
}
