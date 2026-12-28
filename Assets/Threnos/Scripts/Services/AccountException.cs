using System;

namespace Threnos.Services
{
    /// <summary>Something could not be loaded from the player's account, saved in it or deleted.</summary>
    public sealed class AccountException : Exception
    {
        public AccountException(AccountProblem problem, Exception cause)
            : base($"{problem}: {cause?.Message}", cause)
        {
            Problem = problem;
        }

        public AccountProblem Problem { get; }
    }
}
