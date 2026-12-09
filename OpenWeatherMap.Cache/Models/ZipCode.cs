// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;

namespace OpenWeatherMap.Cache.Models;

/// <summary>
/// Struct for the location with zip code (postal code) and country.
/// </summary>
public struct ZipCode : ILocationQuery, IEquatable<ZipCode>
{
    private string _zip;
    private string _countryCode;

    /// <summary>
    /// Initializes a new instance of the <see cref="ZipCode"/> struct.
    /// </summary>
    /// <param name="zip">The zip code (postal code) of the location.</param>
    /// <param name="countryCode">The 2 letter ISO 3166-1 alpha-2 country code of the location.</param>
    public ZipCode(string zip, string countryCode)
    {
        Zip = zip;
        CountryCode = countryCode;
    }

    /// <summary>
    /// Gets or sets the zip code (postal code) of the <see cref="ZipCode"/>.
    /// </summary>
    public string Zip
    {
        readonly get
        {
            return _zip;
        }

        set
        {
            _zip = value?.Trim().ToLowerInvariant()
                ?? throw new ArgumentNullException(nameof(value));
        }
    }

    /// <summary>
    /// Gets or sets the 2 letter ISO 3166-1 alpha-2 country code of the <see cref="ZipCode"/>.
    /// </summary>
    public string CountryCode
    {
        readonly get
        {
            return _countryCode;
        }

        set
        {
            _countryCode = value?.Trim().ToLowerInvariant()
                ?? throw new ArgumentNullException(nameof(value));
        }
    }

    /// <summary>
    /// Determines whether two <see cref="ZipCode"/> instances are equal.
    /// </summary>
    /// <param name="left">The first <see cref="ZipCode"/> to compare.</param>
    /// <param name="right">The second <see cref="ZipCode"/> to compare.</param>
    /// <returns><see langword="true"/> if the instances are equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator ==(ZipCode left, ZipCode right)
        => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="ZipCode"/> instances are not equal.
    /// </summary>
    /// <param name="left">The first <see cref="ZipCode"/> to compare.</param>
    /// <param name="right">The second <see cref="ZipCode"/> to compare.</param>
    /// <returns><see langword="true"/> if the instances are not equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator !=(ZipCode left, ZipCode right)
        => !(left == right);

    /// <inheritdoc cref="IEquatable{T}.Equals(T)"/>
    public readonly bool Equals(ZipCode other)
        => Zip.Equals(other.Zip, StringComparison.Ordinal) && CountryCode.Equals(other.CountryCode, StringComparison.Ordinal);

    /// <inheritdoc cref="IEquatable{T}.Equals(T)"/>
    public override readonly bool Equals(object obj)
        => obj is ZipCode other && Equals(other);

    /// <summary>
    /// Returns a hash code for this <see cref="ZipCode"/>.
    /// </summary>
    /// <returns>A hash code for the current <see cref="ZipCode"/>.</returns>
    public override readonly int GetHashCode()
        => HashCode.Combine(Zip, CountryCode);
}
