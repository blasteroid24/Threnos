using System.Runtime.CompilerServices;

// Lets the tests check animation timing and the HUD, which nothing else outside the game needs.
[assembly: InternalsVisibleTo("Threnos.Tests.EditMode")]
[assembly: InternalsVisibleTo("Threnos.Tests.PlayMode")]

// Lets the menu switch the dev tools.
[assembly: InternalsVisibleTo("Threnos.Editor")]
