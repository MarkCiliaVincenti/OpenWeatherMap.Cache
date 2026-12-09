// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using UnitsNet;

namespace OpenWeatherMap.Cache.Models;

/// <summary>
/// Struct for readings.
/// </summary>
[Serializable]
public struct Readings : IEquatable<Readings>
{
    internal Readings(ApiWeatherResult apiWeatherResult)
    {
        var apiWeather = apiWeatherResult.Weather;
        if (apiWeather == null || apiWeather.Length == 0)
        {
            Weather = [];
        }
        else
        {
            Weather = new WeatherCondition[apiWeather.Length];
            for (var i = 0; i < apiWeather.Length; i++)
            {
                var weather = apiWeather[i];
                Weather[i] = new WeatherCondition
                {
                    ConditionId = weather.Id,
                    Main = weather.Main,
                    Description = weather.Description,
                    IconId = weather.Icon
                };
            }
        }

        Temperature = Temperature.FromKelvins(apiWeatherResult.Main.Temp);
        FeelsLike = Temperature.FromKelvins(apiWeatherResult.Main.FeelsLike);
        Pressure = Pressure.FromHectopascals(apiWeatherResult.Main.Pressure);
        Humidity = RelativeHumidity.FromPercent(apiWeatherResult.Main.Humidity);
        MinimumTemperature = Temperature.FromKelvins(apiWeatherResult.Main.TempMin);
        MaximumTemperature = Temperature.FromKelvins(apiWeatherResult.Main.TempMax);
        if (apiWeatherResult.Main.SeaLevel.HasValue)
        {
            SeaLevelPressure = Pressure.FromHectopascals(apiWeatherResult.Main.SeaLevel.Value);
        }

        if (apiWeatherResult.Main.GrndLevel.HasValue)
        {
            GroundLevelPressure = Pressure.FromHectopascals(apiWeatherResult.Main.GrndLevel.Value);
        }

        WindSpeed = Speed.FromMetersPerSecond(apiWeatherResult.Wind.Speed);
        WindDirection = Angle.FromDegrees(apiWeatherResult.Wind.Deg);
        if (apiWeatherResult.Wind.Gust.HasValue)
        {
            WindGust = Speed.FromMetersPerSecond(apiWeatherResult.Wind.Gust.Value);
        }

        Cloudiness = Ratio.FromPercent(apiWeatherResult.Clouds.All);
        if (apiWeatherResult.Rain != null)
        {
            RainfallLastHour = Length.FromMillimeters(apiWeatherResult.Rain.Value.OneHour);
            RainfallLastThreeHours = Length.FromMillimeters(apiWeatherResult.Rain.Value.ThreeHours);
        }

        if (apiWeatherResult.Snow != null)
        {
            SnowfallLastHour = Length.FromMillimeters(apiWeatherResult.Snow.Value.OneHour);
            SnowfallLastThreeHours = Length.FromMillimeters(apiWeatherResult.Snow.Value.ThreeHours);
        }

        MeasuredTime = DateTimeOffset.FromUnixTimeSeconds(apiWeatherResult.Dt).UtcDateTime;
        CountryCode = apiWeatherResult.Sys.Country;
        Sunrise = DateTimeOffset.FromUnixTimeSeconds(apiWeatherResult.Sys.Sunrise).UtcDateTime;
        Sunset = DateTimeOffset.FromUnixTimeSeconds(apiWeatherResult.Sys.Sunset).UtcDateTime;
        TimeZoneOffset = TimeSpan.FromSeconds(apiWeatherResult.Timezone);
        CityId = apiWeatherResult.Id;
        CityName = apiWeatherResult.Name;
        FetchedTime = DateTime.UtcNow;
    }

    internal Readings(OpenWeatherMapCacheException exception)
    {
        FetchedTime = DateTime.UtcNow;
        Exception = exception;
    }

    /// <summary>
    /// Gets weather conditions.
    /// </summary>
    public WeatherCondition[] Weather { get; internal set; }

    /// <summary>
    /// Gets the temperature of the <see cref="Readings"/>.
    /// </summary>
    public Temperature Temperature { get; internal set; }

    /// <summary>
    /// Gets temperature. This temperature parameter accounts for the human perception of weather.
    /// </summary>
    public Temperature FeelsLike { get; internal set; }

    /// <summary>
    /// Gets the pressure of the <see cref="Readings"/>.
    /// </summary>
    public Pressure Pressure { get; internal set; }

    /// <summary>
    /// Gets the humidity of the <see cref="Readings"/>.
    /// </summary>
    public RelativeHumidity Humidity { get; internal set; }

    /// <summary>
    /// Gets minimum temperature at the moment. This is minimal currently observed temperature (within large megalopolises and urban areas).
    /// </summary>
    public Temperature MinimumTemperature { get; internal set; }

    /// <summary>
    /// Gets maximum temperature at the moment. This is maximal currently observed temperature (within large megalopolises and urban areas).
    /// </summary>
    public Temperature MaximumTemperature { get; internal set; }

    /// <summary>
    /// Gets atmospheric pressure at sea level.
    /// </summary>
    public Pressure? SeaLevelPressure { get; internal set; }

    /// <summary>
    /// Gets atmospheric pressure at ground level.
    /// </summary>
    public Pressure? GroundLevelPressure { get; internal set; }

    /// <summary>
    /// Gets wind speed.
    /// </summary>
    public Speed WindSpeed { get; internal set; }

    /// <summary>
    /// Gets wind direction.
    /// </summary>
    public Angle WindDirection { get; internal set; }

    /// <summary>
    /// Gets wind gust.
    /// </summary>
    public Speed? WindGust { get; internal set; }

    /// <summary>
    /// Gets cloudiness.
    /// </summary>
    public Ratio Cloudiness { get; internal set; }

    /// <summary>
    /// Gets rainfall in the last hour.
    /// </summary>
    public Length? RainfallLastHour { get; internal set; }

    /// <summary>
    /// Gets rainfall in the last three hours.
    /// </summary>
    public Length? RainfallLastThreeHours { get; internal set; }

    /// <summary>
    /// Gets snowfall in the last hour.
    /// </summary>
    public Length? SnowfallLastHour { get; internal set; }

    /// <summary>
    /// Gets snowfall in the last three hours.
    /// </summary>
    public Length? SnowfallLastThreeHours { get; internal set; }

    /// <summary>
    /// Gets two-letter country code.
    /// </summary>
    public string CountryCode { get; internal set; }

    /// <summary>
    /// Gets the sunrise time in UTC.
    /// </summary>
    public DateTime Sunrise { get; internal set; }

    /// <summary>
    /// Gets the sunset time in UTC.
    /// </summary>
    public DateTime Sunset { get; internal set; }

    /// <summary>
    /// Gets the offset for the time zone from UTC.
    /// </summary>
    public TimeSpan TimeZoneOffset { get; internal set; }

    /// <summary>
    /// Gets the city id.
    /// </summary>
    public int CityId { get; internal set; }

    /// <summary>
    /// Gets the city name.
    /// </summary>
    public string CityName { get; internal set; }

    /// <summary>
    /// Gets the time the <see cref="Readings"/> object was fetched, in UTC.
    /// </summary>
    public DateTime FetchedTime { get; internal set; }

    /// <summary>
    /// Gets the time the <see cref="Readings"/> data was updated by OpenWeatherMap, in UTC.
    /// </summary>
    public DateTime MeasuredTime { get; internal set; }

    /// <summary>
    /// Gets the <see cref="OpenWeatherMapCacheException"/> that was thrown while getting the readings.
    /// </summary>
    public OpenWeatherMapCacheException Exception { get; internal set; }

    /// <summary>
    /// Gets a value indicating whether indicates whether the <see cref="Readings"/> were successful or not.
    /// </summary>
    public readonly bool IsSuccessful => Exception == null;

    /// <summary>
    /// Gets a value indicating whether the <see cref="Readings"/> were retrieved from cache or directly from the API.
    /// </summary>
    public bool IsFromCache { get; internal set; }

    /// <summary>
    /// Gets a value indicating whether an API request needed to be made or not to service the request.
    /// </summary>
    public bool ApiRequestMade { get; internal set; }

    /// <summary>
    /// Determines whether two specified <see cref="Readings"/> values are equal.
    /// </summary>
    /// <param name="left">The first value to compare.</param>
    /// <param name="right">The second value to compare.</param>
    /// <returns><see langword="true"/> if the values are equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator ==(Readings left, Readings right)
        => left.Equals(right);

    /// <summary>
    /// Determines whether two specified <see cref="Readings"/> values are unequal.
    /// </summary>
    /// <param name="left">The first value to compare.</param>
    /// <param name="right">The second value to compare.</param>
    /// <returns><see langword="true"/> if the values are unequal; otherwise, <see langword="false"/>.</returns>
    public static bool operator !=(Readings left, Readings right)
        => !(left == right);

    /// <inheritdoc cref="IEquatable{T}.Equals(T)"/>
    public readonly bool Equals(Readings other)
        => FetchedTime.Equals(other.FetchedTime) && MeasuredTime.Equals(other.MeasuredTime);

    /// <inheritdoc cref="IEquatable{T}.Equals(T)"/>
    public override readonly bool Equals(object obj)
        => obj is Readings other && Equals(other);

    /// <summary>
    /// Returns the hash code for these readings.
    /// </summary>
    /// <returns>A hash code for the current readings.</returns>
    public override readonly int GetHashCode()
        => HashCode.Combine(FetchedTime, MeasuredTime);
}

/// <summary>
/// Struct for weather conditions.
/// </summary>
[Serializable]
public struct WeatherCondition : IEquatable<WeatherCondition>
{
    /// <summary>
    /// Gets weather condition id.
    /// </summary>
    public int ConditionId { get; internal set; }

    /// <summary>
    /// Gets group of weather parameters (Rain, Snow, Extreme etc.)
    /// </summary>
    public string Main { get; internal set; }

    /// <summary>
    /// Gets weather condition within the group.
    /// </summary>
    public string Description { get; internal set; }

    /// <summary>
    /// Gets weather icon id.
    /// </summary>
    public string IconId { get; internal set; }

    /// <summary>
    /// Determines whether two specified <see cref="WeatherCondition"/> values are equal.
    /// </summary>
    /// <param name="left">The first value to compare.</param>
    /// <param name="right">The second value to compare.</param>
    /// <returns><see langword="true"/> if the values are equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator ==(WeatherCondition left, WeatherCondition right)
        => left.Equals(right);

    /// <summary>
    /// Determines whether two specified <see cref="WeatherCondition"/> values are unequal.
    /// </summary>
    /// <param name="left">The first value to compare.</param>
    /// <param name="right">The second value to compare.</param>
    /// <returns><see langword="true"/> if the values are unequal; otherwise, <see langword="false"/>.</returns>
    public static bool operator !=(WeatherCondition left, WeatherCondition right)
        => !(left == right);

    /// <inheritdoc cref="IEquatable{T}.Equals(T)"/>
    public readonly bool Equals(WeatherCondition other)
        => ConditionId.Equals(other.ConditionId);

    /// <inheritdoc cref="IEquatable{T}.Equals(T)"/>
    public override readonly bool Equals(object obj)
        => obj is WeatherCondition other && Equals(other);

    /// <summary>
    /// Returns the hash code for this weather condition.
    /// </summary>
    /// <returns>A hash code for the current weather condition.</returns>
    public override readonly int GetHashCode()
        => HashCode.Combine(ConditionId);
}
