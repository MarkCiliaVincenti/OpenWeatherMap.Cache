// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;

namespace OpenWeatherMap.Cache.Models;

/// <summary>
/// Struct for the location with city name and optional country.
/// </summary>
public struct City : ILocationQuery, IEquatable<City>
{
    private string _cityName;
    private string _countryCode;

    /// <summary>
    /// Initializes a new instance of the <see cref="City"/> struct.
    /// </summary>
    /// <param name="cityName">The city name of the location.</param>
    /// <param name="countryCode">Optional 2 letter ISO 3166-1 alpha-2 country code of the location.</param>
    public City(string cityName, string countryCode = "")
    {
        CityName = cityName;
        CountryCode = countryCode;
    }

    /// <summary>
    /// Gets or sets the city name of the <see cref="City"/>.
    /// </summary>
    public string CityName
    {
        readonly get
        {
            return _cityName;
        }

        set
        {
            _cityName = value?.Trim().ToLowerInvariant()
                ?? throw new ArgumentNullException(nameof(value));
        }
    }

    /// <summary>
    /// Gets or sets optional 2 letter ISO 3166-1 alpha-2 country code of the <see cref="City"/>.
    /// </summary>
    public string CountryCode
    {
        readonly get
        {
            return _countryCode;
        }

        set
        {
            _countryCode = value?.Trim().ToLowerInvariant();
        }
    }

    /// <summary>
    /// Determines whether two <see cref="City"/> instances are equal.
    /// </summary>
    /// <param name="left">The first <see cref="City"/> to compare.</param>
    /// <param name="right">The second <see cref="City"/> to compare.</param>
    /// <returns><see langword="true"/> if the instances are equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator ==(City left, City right)
        => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="City"/> instances are not equal.
    /// </summary>
    /// <param name="left">The first <see cref="City"/> to compare.</param>
    /// <param name="right">The second <see cref="City"/> to compare.</param>
    /// <returns><see langword="true"/> if the instances are not equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator !=(City left, City right)
        => !(left == right);

    /// <inheritdoc cref="IEquatable{T}.Equals(T)"/>
    public readonly bool Equals(City other)
        => CityName.Equals(other.CityName, StringComparison.Ordinal) && CountryCode.Equals(other.CountryCode, StringComparison.Ordinal);

    /// <inheritdoc cref="IEquatable{T}.Equals(T)"/>
    public override readonly bool Equals(object obj)
        => obj is City other && Equals(other);

    /// <summary>
    /// Returns a hash code for this <see cref="City"/>.
    /// </summary>
    /// <returns>A hash code for the current <see cref="City"/>.</returns>
    public override readonly int GetHashCode()
        => HashCode.Combine(CityName, CountryCode);
}
