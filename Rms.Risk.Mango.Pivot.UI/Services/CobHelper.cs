/* 
 *                                dbMango
 *
 * Copyright 2025 Deutsche Bank AG
 * SPDX-License-Identifier: Apache-2.0
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */
﻿using System.Globalization;

namespace Rms.Risk.Mango.Pivot.UI.Services;

/// <summary>Parses and calculates close-of-business dates using London time.</summary>
public static class CobHelper
{
    /// <summary>Default close-of-business date format.</summary>
    public const string CobFormat = "yyyy-MM-dd";

    /// <summary>Returns the supplied date or the latest close-of-business date.</summary>
    public static DateTime ConvertToDefault(DateTimeOffset? cob) => cob?.Date ?? GetLatestCob();

    /// <summary>Parses supported date and date-time formats, or returns null when invalid.</summary>
    public static DateTimeOffset? ConvertStringToOffset(string? cobStr)
    {
        if ( !string.IsNullOrWhiteSpace(cobStr) &&
            (
                DateTime.TryParseExact(cobStr, "yyyy-MM-dd",          CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var res)
             || DateTime.TryParseExact(cobStr, "dd-MM-yyyy",          CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out res)
             || DateTime.TryParseExact(cobStr, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out res)
             || DateTime.TryParseExact(cobStr, "dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out res)
            )
           )
        {
            return res;
        }

        return null;
    }

    /// <summary>Parses a close-of-business date or returns the latest date if parsing fails.</summary>
    public static DateTime ConvertToDefault(string? cobStr)
    {
        var cob = ConvertStringToOffset( cobStr );
        if ( cob != null )
            return cob.Value.DateTime;
        return GetLatestCob();
    }

    /// <summary>Calculates the latest close-of-business weekday using London time.</summary>
    public static DateTime GetLatestCob()
    {
        var timeInLondon = DateUtil.UTCToLondon( DateTime.UtcNow );

        var mostRecentCob = (timeInLondon + TimeSpan.FromHours(7)).Date - TimeSpan.FromDays(1);
        var cob = mostRecentCob;

        // ReSharper disable once PossibleInvalidOperationException
        if (cob.DayOfWeek == DayOfWeek.Sunday)
            cob = cob - TimeSpan.FromDays(2);
        if (cob.DayOfWeek == DayOfWeek.Saturday)
            cob = cob - TimeSpan.FromDays(1);

        return cob;
    }

    /// <summary>Returns the latest close-of-business date and, when requested, preceding weekdays.</summary>
    public static List<DateTime> GetLastNCobDates(int n)
    {
        var latestCob = GetLatestCob();
        var cobDates  = new List<DateTime>
        {
            latestCob
        };
        for ( var day = 1; day < n; day++ )
        {
            cobDates.Add(WeekdaysBackward(DateOnly.FromDateTime(latestCob), day).ToDateTime(TimeOnly.MinValue));
        }

        return cobDates;
    }

    /// <summary>Checks whether the date falls on Saturday or Sunday.</summary>
    public static bool IsWeekendDay(DateOnly date)
        => date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday;

    /// <summary>Moves backward by the specified number of weekdays.</summary>
    public static DateOnly WeekdaysBackward(DateOnly baseDate, int days)
    {
        while (days > 0)
        {
            baseDate = baseDate.AddDays(-1);
            if (!IsWeekendDay(baseDate))
                --days;
        }
        return baseDate;
    }
}
