using System;
using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// A Thousand Folds. She folds shut, and five paper copies of her open around the target. Each strikes once, comes apart, and its sheets
    /// wrap one part of the body. The wrapping closes to one packet that hangs in the air and cracks, and she comes back and kicks it open.
    /// </summary>
    internal sealed class PaperFinale
    {
        private const float PacketSize = 0.72f;
        private const float PacketStretch = 1.12f;

        /// <summary>The packet's middle is so far above and behind the hips of somebody who is curled up in it.</summary>
        private const float AboveHips = 0.4f;
        private const float BehindHips = 0.16f;

        /// <summary>A dummy stands upright in it.</summary>
        private const float DummyMiddle = 0.96f;
        private const float DummyStretch = 1.36f;

        /// <summary>A strike goes so far into the space of the target, so it ends on the body and not in front of it.</summary>
        private const float Surface = 0.12f;
        private const float WaitingRoom = 0.42f;
        private const float StepsInTicks = 9f;
        private const float StanceApart = 9f;
        private const float CrackGap = 0.24f;
        private const float TickSeconds = 1f / CombatClock.TicksPerSecond;
        private const int NextCopy = 4;

        private readonly PaperFigure[] _figures;
        private readonly PaperSheets _sheets;
        private readonly WindLines _wind;
        private readonly PaperPacket _packet;
        private readonly PaperWrap _wrap = new PaperWrap();
        private readonly CapturedFinisher _clips;
        private readonly AnimationClip _stance;
        private Vector3 _target;
        private Vector3 _front;
        private Vector3 _middle;
        private int _lastFrame;

        /// <param name="figures">One for each strike.</param>
        public PaperFinale(
            PaperFigure[] figures, PaperSheets sheets, WindLines wind, PaperPacket packet, CapturedFinisher clips, AnimationClip stance)
        {
            if (figures.Length != PaperWrap.Groups)
                throw new ArgumentException($"Needs {PaperWrap.Groups} figures.", nameof(figures));

            _figures = figures;
            _sheets = sheets;
            _wind = wind;
            _packet = packet;
            _clips = clips;
            _stance = stance;
        }

        /// <summary>Whether a copy struck on this tick.</summary>
        public bool HasHit { get; private set; }

        public Vector3 Place { get; private set; }

        /// <summary>Whether the target is inside the packet, where nobody sees it.</summary>
        public bool HoldsTarget { get; private set; }

        internal PaperWrap Wrap => _wrap;

        public void Forget()
        {
            _lastFrame = 0;
            HasHit = false;
            HoldsTarget = false;
            _wrap.Forget();
        }

        /// <param name="her">Where she herself is shown, on the floor.</param>
        /// <param name="body">The target, or null for a dummy.</param>
        public void Tick(FighterState side, float frame, float pace, Vector3 her, FighterBody body, Material shadow)
        {
            HasHit = false;
            HoldsTarget = false;
            if (side.Action != FighterAction.Finisher)
            {
                if (_lastFrame > 0) End();
                return;
            }

            var finisher = side.Data.Finisher;
            if (side.Frame < _lastFrame || _lastFrame == 0) Begin(side);
            var toBurst = finisher.BurstFrame - frame;
            HoldsTarget = body != null && PaperPath.HoldsTarget(finisher, frame);
            FollowTarget(body, toBurst);
            if (Passes(side.Frame, NextCopy))
            {
                _sheets.Scatter(her + Vector3.up * 1.1f, Vector3.up, 1.4f, 26, 0.13f, 4.4f, 70, 0.3f);
                for (var i = 0; i < 4; i++) _wind.Around(her + Vector3.up * (0.5f + 0.35f * i), 0.45f, 0.3f, 0.04f, 18, 0.4f, 0.6f, i);
            }

            for (var i = 0; i < finisher.Strikes; i++) ShowCopy(side, i, frame, her, shadow);
            ShowWrapping(finisher, frame, pace, body);
            ShowPacket(side, finisher, frame, her, body);
            if (Passes(side.Frame, finisher.BurstFrame)) Burst();
            if (Passes(side.Frame, finisher.BurstFrame + FallPath.LandTick)) Land(body);
            _lastFrame = Mathf.Max(1, side.Frame);
        }

        private void Begin(FighterState side)
        {
            Forget();
            _target = GroundSpace.ToWorld(side.Opponent.Position);
            _front = (GroundSpace.ToWorld(side.Position) - _target).normalized;
        }

        private void End()
        {
            Forget();
            foreach (var figure in _figures) figure.Hide();
        }

        private void FollowTarget(FighterBody body, float toBurst)
        {
            // Once it has burst, they fly on without it.
            if (toBurst <= 0f) return;

            var bob = Vector3.up * (0.025f * Mathf.Sin(toBurst * 0.13f));
            _middle = bob + (body == null
                ? _target + Vector3.up * DummyMiddle
                : body.Middle + Vector3.up * AboveHips - _front * BehindHips);
        }

        private void ShowCopy(FighterState side, int index, float frame, Vector3 her, Material shadow)
        {
            var finisher = side.Data.Finisher;
            var figure = _figures[index];
            var hitFrame = finisher.FirstStrike + index * finisher.StrikeGap;
            var since = frame - hitFrame;
            var strike = _clips.StrikeAt(index);
            var way = Quaternion.Euler(0f, PaperPath.SideOf(index), 0f) * _front;
            if (Passes(side.Frame, hitFrame + PaperPath.CopyStays - 1)) ComeApart(index, figure.Middle);
            if (since >= PaperPath.CopyStays)
            {
                if (figure.IsShown) figure.Hide();
                return;
            }

            var opens = PaperPath.CopyOpens(index, frame);
            if (opens <= 0f) return;

            // It waits a step away, and steps in with the strike.
            var away = strike.Reach + Surface + WaitingRoom * (1f - Ramp.Up(since, -StepsInTicks, 0f));
            var place = Vector3.Lerp(her, _target + way * away, PaperPath.CopyArrives(index, frame));
            place.y = 0f;
            var frames = side.Data.FindMove(strike.MoveId).Frames;
            var moveFrame = frames.FirstActiveFrame + since;
            var pose = new Pose(place, Quaternion.LookRotation(-way, Vector3.up));
            if (moveFrame > 0f) figure.Show(strike.Clip, strike.TimeAt(frames, moveFrame), pose, opens, shadow);
            else figure.Show(_stance, (frame + index * StanceApart) * TickSeconds % _stance.length, pose, opens, shadow);

            if (!Passes(side.Frame, hitFrame)) return;

            HasHit = true;
            var box = side.Data.FindMove(strike.MoveId).Hit.Box;
            Place = _target + way * 0.2f + Vector3.up * ((box.Bottom + box.Top) * 0.5f * GroundSpace.MetersPerUnit);
            _sheets.Scatter(Place, -way, 0.9f, 14, 0.12f, 7f, 60);
            _wind.Out(Place, 7, 0.75f, 0.045f, 12, 0.55f);
            _wind.Along(Place + way * 0.5f, Place - way * 0.9f, 0f, 0.07f, 12, 0.5f);
        }

        private void ComeApart(int index, Vector3 middle)
        {
            _wrap.Send(index, middle);
            _sheets.Scatter(middle, (_target - middle).normalized + Vector3.up * 1.2f, 0.8f, 8, 0.11f, 2.4f, 60, 0.4f);
            for (var i = 0; i < 3; i++)
                _wind.Around(new Vector3(_target.x, _middle.y - 0.55f + 0.35f * i, _target.z), 0.55f, 0.35f, 0.035f, 18, 0.38f, 0.6f, i * 2);
        }

        private void ShowWrapping(FinisherData finisher, float frame, float pace, FighterBody body)
        {
            var toBurst = finisher.BurstFrame - frame;
            if (toBurst < PaperPath.ClosedBy) return;

            var drawnIn = Ramp.Up(-toBurst, -PaperPath.DrawnInFrom, -PaperPath.DrawnInBy);
            // Nobody could get a dummy to curl up.
            var radius = body == null ? PacketSize * 1.1f : PacketSize * 0.62f;
            _wrap.Show(_sheets, body, new Pose(_target, Quaternion.LookRotation(_front, Vector3.up)), pace, _middle, radius, drawnIn);
        }

        private void ShowPacket(FighterState side, FinisherData finisher, float frame, Vector3 her, FighterBody body)
        {
            var toBurst = finisher.BurstFrame - frame;
            for (var i = 0; i < 3; i++)
            {
                if (!Passes(side.Frame, finisher.BurstFrame - PaperPath.DrawnInFrom - 6 + i * 6)) continue;

                _wind.Around(_middle, 0.8f, 0.6f, 0.05f, 22, 0.42f, 0.9f);
                _wind.Around(_middle + Vector3.down * 0.6f, 0.6f, 0.8f, 0.04f, 22, 0.35f, 0.9f, 2);
            }

            if (toBurst <= 0f || toBurst > PaperPath.ClosesFrom) return;

            var closed = Mathf.InverseLerp(PaperPath.ClosesFrom, PaperPath.ClosedBy, toBurst);
            var size = PacketSize;
            var gap = 0f;
            for (var i = 0; i < PaperPath.CrackCount; i++)
            {
                var since = frame - PaperPath.CrackFrame(finisher, i);
                if (since < 0f) continue;

                gap += CrackGap * (1f - Mathf.Pow(1f - Mathf.Clamp01(since / 3f), 4f));
                size *= 1f + 0.03f * Ramp.UpAndDown(since, -1f, 1f, 2f, 7f);
                if (!Passes(side.Frame, PaperPath.CrackFrame(finisher, i))) continue;

                _wind.Out(_middle, 8, 1.15f, 0.03f, 10, 0.4f, 0.7f);
                _sheets.Scatter(_middle, Vector3.up * 0.2f, 1.5f, 5, 0.1f, 3f, 60, 0.7f);
            }

            // It can hardly hold what is in it.
            if (toBurst < 7f) size *= 1f + 0.012f * Mathf.Sin(frame * 2.7f);
            var turn = Quaternion.Euler(0f, 20f + 0.5f * (PaperPath.ClosesFrom - toBurst), 0f) *
                (body == null ? Quaternion.identity : Quaternion.Euler(12f, 0f, 0f));
            _packet.Show(_sheets, _middle, turn, size, gap, closed, body == null ? DummyStretch : PacketStretch);

            if (Passes(side.Frame, finisher.BurstFrame - PaperPath.BackFrom))
                _sheets.Scatter(her + Vector3.up * 1.1f, Vector3.up, 1.4f, 14, 0.11f, 3f, 60, 0.25f);
            if (!Passes(side.Frame, finisher.BurstFrame - PaperPath.LeapsAt)) return;

            _wind.Ring(her + Vector3.up * 0.03f, 0.15f, 1.2f, 0.18f, 18, 0.4f);
            for (var i = 0; i < 3; i++)
                _wind.Along(her + Vector3.up * 0.3f, _middle + _front * 0.6f + Vector3.up * (0.12f * i - 0.1f), 0.2f, 0.05f, 16, 0.35f, i * 2);
        }

        private void Burst()
        {
            _sheets.Scatter(_middle, Vector3.up * 0.4f, 2f, 86, 0.18f, 13f, 60, 0.45f);
            _sheets.Scatter(_middle, Vector3.up * 0.2f, 2.4f, 44, 0.27f, 19f, 46, 0.45f);
            _sheets.Scatter(_middle, -_front, 0.7f, 30, 0.28f, 14f, 54, 0.4f);
            _wind.Out(_middle, 22, 3.2f, 0.11f, 22, 0.6f);
            _wind.Out(_middle, 12, 2.3f, 0.07f, 24, 0.45f, 0.25f, 2);
            _wind.Along(_middle + _front * 0.9f, _middle - _front * 2.7f + Vector3.down * 0.4f, 0.1f, 0.2f, 14, 0.55f);
        }

        /// <summary>They crash onto the floor, and the paper that lies there jumps.</summary>
        private void Land(FighterBody body)
        {
            var at = body == null ? _target : body.Middle;
            at.y = 0.03f;
            _wind.Ring(at, 0.3f, 3.2f, 0.4f, 26, 0.5f);
            _wind.Ring(at, 0.2f, 2.2f, 0.2f, 26, 0.4f, 4);
            _wind.Out(at + Vector3.up * 0.1f, 10, 1.4f, 0.06f, 18, 0.4f, 0.15f);
            _sheets.Scatter(at + Vector3.up * 0.1f, Vector3.up, 0.9f, 26, 0.18f, 6f, 70, 0.4f);
        }

        /// <summary>Whether this tick is the one that gets there. In slow motion combat waits on some ticks.</summary>
        private bool Passes(int frame, int at) => _lastFrame < at && frame >= at;
    }
}
