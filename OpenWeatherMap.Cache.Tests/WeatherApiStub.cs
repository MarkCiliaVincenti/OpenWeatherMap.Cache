// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using OpenWeatherMap.Cache.Constants;
using static OpenWeatherMap.Cache.Enums;

namespace OpenWeatherMap.Cache.Tests;

internal static class WeatherApiStub
{
    internal const string WeatherJson = """
        {
          "coord": { "lon": -122.1237, "lat": 48.6371 },
          "weather": [{ "id": 800, "main": "Clear", "description": "clear sky", "icon": "01d" }],
          "base": "stations",
          "main": {
            "temp": 292, "feels_like": 291, "temp_min": 290, "temp_max": 294,
            "pressure": 1013, "humidity": 60, "sea_level": 1014, "grnd_level": 998
          },
          "visibility": 10000,
          "wind": { "speed": 3, "deg": 180, "gust": 7 },
          "clouds": { "all": 10 },
          "rain": { "1h": 1, "3h": 2 },
          "snow": { "1h": 3, "3h": 4 },
          "dt": 1700000000,
          "sys": { "type": 2, "id": 42, "message": 0.1, "country": "US", "sunrise": 1699980000, "sunset": 1700020000 },
          "timezone": -28800,
          "id": 123,
          "name": "Test City",
          "cod": 200
        }
        """;

    internal static OpenWeatherMapCache CreateCache(
        int apiCachePeriod = 1000,
        FetchMode fetchMode = FetchMode.AlwaysUseLastMeasuredButExtendCache,
        int resiliencyPeriod = OpenWeatherMapCacheDefaults.DefaultResiliencyPeriod,
        int timeout = OpenWeatherMapCacheDefaults.DefaultTimeout,
        string logPath = null,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send = null)
    {
        send ??= (_, _) => Respond(WeatherJson);
        return new OpenWeatherMapCache(new Factory(send), "test-key", apiCachePeriod, fetchMode, resiliencyPeriod, timeout, logPath);
    }

    internal static Task<HttpResponseMessage> Respond(string body, HttpStatusCode status = HttpStatusCode.OK)
    {
        return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
    }

    internal sealed class Factory(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
#pragma warning disable CA2000 // Dispose objects before losing scope
            return new HttpClient(new Handler(send), true);
#pragma warning restore CA2000 // Dispose objects before losing scope
        }
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => send(request, cancellationToken);
    }
}
