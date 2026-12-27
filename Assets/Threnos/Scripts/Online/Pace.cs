using System;

namespace Threnos.Online
{
    /// <summary>
    /// Keeps the two devices at the same tick. Neither knows when the other one started, and no two clocks run equally fast. Whoever is
    /// ahead has to guess nearly everything, so it leaves out a tick now and then until both are level.
    /// Each side sees how far it is ahead of what it last heard, and is told how far ahead the other one sees itself. What the packets
    /// need on their way is the same in both numbers, so half the difference is how far ahead this side really is.
    /// </summary>
    internal sealed class Pace
    {
        /// <summary>Single packets are late or lost, so it looks at many before it does anything.</summary>
        private const int TicksToLook = 40;

        /// <summary>One left out tick is not seen. Several in a row would be.</summary>
        private const int TicksBetweenHolds = 4;

        /// <summary>After it held back, the old numbers are still on their way for a while.</summary>
        private const int TicksToSettle = 30;

        private int _ownLeads;
        private int _otherLeads;
        private int _looked;
        private int _holds;
        private int _rest;

        /// <summary>How long a packet needs to the other side and back, in ticks. 0 until it is known.</summary>
        public int RoundTrip { get; private set; }

        /// <summary>Call once a tick.</summary>
        /// <param name="ownLead">Ticks between this side and the newest it has heard of the other one.</param>
        /// <param name="otherLead">The same number, as the other side last said it.</param>
        /// <returns>Whether to leave out this tick.</returns>
        public bool HoldsBack(int ownLead, int otherLead)
        {
            if (_rest > 0)
            {
                _rest--;
                return false;
            }

            if (_holds > 0)
            {
                _holds--;
                _rest = _holds > 0 ? TicksBetweenHolds : TicksToSettle;
                return true;
            }

            _ownLeads += ownLead;
            _otherLeads += otherLead;
            if (++_looked < TicksToLook) return false;

            RoundTrip = Math.Max(1, (_ownLeads + _otherLeads) / TicksToLook);

            // Rounded, so that half a tick or more counts as one.
            _holds = Math.Clamp((_ownLeads - _otherLeads + TicksToLook) / (2 * TicksToLook), 0, RollbackSide.MostGuessedTicks);
            _looked = _ownLeads = _otherLeads = 0;
            return false;
        }
    }
}
