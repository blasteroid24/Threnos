using System.Runtime.CompilerServices;

// Lets the tests check how a moment is saved, which nothing outside combat needs.
[assembly: InternalsVisibleTo("Threnos.Tests.EditMode")]

// Online play decides which events and frames still have to be shown after ticks were played again.
[assembly: InternalsVisibleTo("Threnos.Online")]
