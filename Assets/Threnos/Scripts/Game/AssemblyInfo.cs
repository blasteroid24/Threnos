using System.Runtime.CompilerServices;

// Lets the tests check animation timing, which nothing else outside the game needs.
[assembly: InternalsVisibleTo("Threnos.Tests.EditMode")]
