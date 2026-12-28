using Threnos.Combat;

namespace Threnos.Game
{
    /// <summary>A small picture beside the power bar that shows what only this fighter has. The fighter brings its layout along, see
    /// <see cref="FighterView.Sign"/>.</summary>
    internal interface IFighterSign
    {
        /// <summary>Shows how it is now, without a glide.</summary>
        void Reset(FighterState side);

        /// <summary>Call once per combat tick.</summary>
        void Tick(FighterState side);
    }
}
