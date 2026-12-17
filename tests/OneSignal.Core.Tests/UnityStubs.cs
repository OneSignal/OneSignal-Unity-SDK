// Stand-ins for the Unity-dependent Core types the linked sources use.
namespace OneSignalSDK.Debug.Utilities
{
    internal static class SDKDebug
    {
        public static readonly List<string> Errors = new List<string>();

        public static void Error(string message) => Errors.Add(message);
    }
}

namespace OneSignalSDK.User
{
    public sealed class UserJwtInvalidatedEventArgs : EventArgs
    {
        public string ExternalId { get; }

        public UserJwtInvalidatedEventArgs(string externalId)
        {
            ExternalId = externalId;
        }
    }
}
