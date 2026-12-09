// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;

namespace OpenWeatherMap.Cache.Models;

/// <summary>
/// Struct for the location with latitude and longitude.
/// </summary>
/// <remarks>
/// Initializes a new instance of <see cref="Location"/>.
/// </remarks>
/// <param name="latitude">The latitude of the location.</param>
/// <param name="longitude">The longitude of the location.</param>
public readonly struct Location(double latitude, double longitude) : ILocationQuery, IEquatable<Location>
{
    /// <summary>
    /// Gets the latitude of the <see cref="Location"/>.
    /// </summary>
    public readonly double Latitude { get; } = latitude;

    /// <summary>
    /// Gets the longitude of the <see cref="Location"/>.
    /// </summary>
    public readonly double Longitude { get; } = longitude;

    /// <summary>
    /// Determines whether two <see cref="Location"/> instances are equal.
    /// </summary>
    /// <param name="left">The first <see cref="Location"/> to compare.</param>
    /// <param name="right">The second <see cref="Location"/> to compare.</param>
    /// <returns><see langword="true"/> if the instances are equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator ==(Location left, Location right)
        => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="Location"/> instances are not equal.
    /// </summary>
    /// <param name="left">The first <see cref="Location"/> to compare.</param>
    /// <param name="right">The second <see cref="Location"/> to compare.</param>
    /// <returns><see langword="true"/> if the instances are not equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator !=(Location left, Location right)
        => !(left == right);

    /// <inheritdoc cref="IEquatable{T}.Equals(T)"/>
    public bool Equals(Location other)
        => Latitude.Equals(other.Latitude) && Longitude.Equals(other.Longitude);

    /// <inheritdoc cref="IEquatable{T}.Equals(T)"/>
    public override bool Equals(object obj)
        => obj is Location other && Equals(other);

    /// <summary>
    /// Returns a hash code for this <see cref="Location"/>.
    /// </summary>
    /// <returns>A hash code for the current <see cref="Location"/>.</returns>
    public override int GetHashCode()
        => HashCode.Combine(Latitude, Longitude);
}
