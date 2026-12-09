// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Http;

namespace OpenWeatherMap.Cache.Services;

internal sealed class DefaultHttpClientFactory(int timeout) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => HttpClientService.CreateHttpClient(timeout);
}
