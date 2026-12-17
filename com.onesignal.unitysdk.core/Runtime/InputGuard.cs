using System;
using System.Collections.Generic;
using OneSignalSDK.Debug.Models;
using OneSignalSDK.Debug.Utilities;

namespace OneSignalSDK
{
    internal static class InputGuard
    {
        public static bool IsMissing(string value, string api)
        {
            if (!string.IsNullOrEmpty(value))
                return false;
            SDKDebug.Error(api + " is required");
            return true;
        }

        // Android updateUserJwt drops a value with a NUL, and every request fails once login stores one.
        public static bool IsUnusableJwtArgument(string value)
        {
            return string.IsNullOrWhiteSpace(value) || value.IndexOf('\0') >= 0;
        }

        // Login then goes ahead without a token; null is the normal no-token case and isn't logged.
        public static bool IsUnusableLoginJwt(string value)
        {
            if (!IsUnusableJwtArgument(value))
                return false;
            if (value != null)
                SDKDebug.Warn(
                    "login: jwt is blank or contains a NUL character, logging in without one"
                );
            return true;
        }

        public static bool IsInvalidJwtArgument(string value, string api)
        {
            if (!IsUnusableJwtArgument(value))
                return false;
            SDKDebug.Error(api + " must not be blank or contain a NUL character");
            return true;
        }

        public static bool IsMissingAny(string[] values, string api)
        {
            if (values == null)
                return IsMissing(null, api);
            foreach (var value in values)
            {
                if (IsMissing(value, api))
                    return true;
            }
            return false;
        }

        public static bool IsNull(object value, string api)
        {
            if (value != null)
                return false;
            SDKDebug.Error(api + " is required");
            return true;
        }

        public static bool IsNotFinite(float value, string api)
        {
            if (!float.IsNaN(value) && !float.IsInfinity(value))
                return false;
            SDKDebug.Error(api + " must be a finite number");
            return true;
        }

        public static bool IsInvalidLogLevel(LogLevel value, string api)
        {
            if (Enum.IsDefined(typeof(LogLevel), value))
                return false;
            SDKDebug.Error(api + " is not a valid log level");
            return true;
        }

        // Native JSON serializers reject NaN and Infinity (Android throws, iOS drops the payload).
        public static Dictionary<string, object> ReplaceNonFiniteNumbers(
            IDictionary<string, object> values
        )
        {
            if (values == null)
                return null;
            var result = new Dictionary<string, object>(values.Count);
            foreach (var pair in values)
                result[pair.Key] = ReplaceNonFiniteNumber(pair.Value);
            return result;
        }

        private static object ReplaceNonFiniteNumber(object value)
        {
            switch (value)
            {
                case double d when double.IsNaN(d) || double.IsInfinity(d):
                case float f when float.IsNaN(f) || float.IsInfinity(f):
                    return null;
                case IDictionary<string, object> dict:
                    return ReplaceNonFiniteNumbers(dict);
                case IList<object> list:
                    var items = new List<object>(list.Count);
                    foreach (var item in list)
                        items.Add(ReplaceNonFiniteNumber(item));
                    return items;
                default:
                    return value;
            }
        }

        public static bool HasMissingEntries(
            IDictionary<string, string> values,
            string api,
            bool allowEmptyValue
        )
        {
            if (values == null)
                return IsNull(values, api);
            foreach (var pair in values)
            {
                if (IsMissing(pair.Key, api + ": key"))
                    return true;
                if (
                    allowEmptyValue
                        ? IsNull(pair.Value, api + ": value")
                        : IsMissing(pair.Value, api + ": value")
                )
                    return true;
            }
            return false;
        }
    }
}
