// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;

namespace OpenWeatherMap.Cache.Models;

/// <summary>
/// Class for exceptions during API calls.
/// </summary>
[Serializable]
#pragma warning disable CA1032 // Implement standard exception constructors
public sealed class OpenWeatherMapCacheException : Exception
#pragma warning restore CA1032 // Implement standard exception constructors
{
    internal OpenWeatherMapCacheException(string message, Exception innerException)
        : base($"Exception during API call: {message}", innerException)
    {
    }
}
