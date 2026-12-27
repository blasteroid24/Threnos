using System;

namespace Threnos.Services
{
    /// <summary>A room could not be opened or entered.</summary>
    public sealed class RoomException : Exception
    {
        public RoomException(RoomProblem problem, Exception cause)
            : base($"{problem}: {cause?.Message}", cause)
        {
            Problem = problem;
        }

        public RoomProblem Problem { get; }
    }
}
