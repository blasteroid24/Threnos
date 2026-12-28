namespace Threnos.Services
{
    /// <summary>Why something about the account did not work, as far as a player can do something about it.</summary>
    public enum AccountProblem
    {
        /// <summary>The device is not on the internet, or Unity's services do not answer.</summary>
        NoInternet,

        /// <summary>The player closed Google's list of accounts.</summary>
        Cancelled,

        /// <summary>The device has no Google account, or no Google services at all.</summary>
        NoGoogle,

        /// <summary>Anything else. The log says what.</summary>
        Unknown,
    }
}
