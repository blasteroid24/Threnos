namespace Threnos.Combat
{
    /// <summary>One tick of input: what is held down, and what was pressed since the last tick.</summary>
    public readonly struct FighterInput
    {
        public FighterInput(FighterButtons held, FighterButtons pressed)
        {
            Held = held;
            Pressed = pressed;
        }

        public FighterButtons Held { get; }
        public FighterButtons Pressed { get; }

        public bool IsHeld(FighterButtons button) => (Held & button) != 0;
        public bool WasPressed(FighterButtons button) => (Pressed & button) != 0;
    }
}
