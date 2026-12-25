using System;
using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The five parts of stone Bako wears. How many are on him always follows from the fight. One that breaks off flies apart in
    /// the blocks it was made of, and in practice the blocks come back out of the floor.
    /// </summary>
    internal sealed class StoneParts : MonoBehaviour
    {
        /// <summary>From the floor back onto the body. The later parts follow a moment after the first.</summary>
        internal const int GrowTicks = 22;
        internal const int GrowLater = 2;

        private const int Life = 90;
        private const float Outward = 2.6f;
        private const float Upward = 1.9f;
        private const float Spin = 9f;

        /// <summary>Blocks thicker than this break in two.</summary>
        private const float SplitFrom = 0.16f;

        [Serializable]
        private struct Block
        {
            public Transform Bone;
            [Tooltip("The middle, seen from the bone.")] public Vector3 Place;
            public Quaternion Turn;
            [Tooltip("In meters.")] public Vector3 Size;
        }

        [Serializable]
        private struct Part
        {
            public GameObject Stone;
            [Tooltip("What is under it, if the body does not have it already.")] public GameObject Bare;
            public Block[] Blocks;
        }

        [SerializeField, Tooltip("In the order in which they break off.")] private Part[] _parts;
        [SerializeField, Tooltip("On the body whose fingers and shoulder the stone holds back.")] private StoneArm _arm;

        private int[] _growing;
        private int _lost;

        /// <summary>How many parts there are.</summary>
        internal int Count => _parts.Length;

        /// <summary>Shows what the fight says at once, without anything flying.</summary>
        public void ResetTo(FighterState side)
        {
            _growing ??= new int[_parts.Length];
            for (var i = 0; i < _growing.Length; i++) _growing[i] = 0;
            _lost = side.ArmorPartsLost;
            ShowParts();
        }

        /// <summary>Call once per combat tick, when the body has its pose.</summary>
        /// <param name="push">Where the blow went that broke something. Its length does not matter.</param>
        public void Tick(FighterState side, Vector3 push, Rubble rubble, StoneDust dust)
        {
            var lost = side.ArmorPartsLost;
            for (var i = _lost; i < lost; i++)
            {
                _growing[i] = 0;
                BreakOff(_parts[i], push, rubble, dust);
            }

            for (var i = lost; i < _lost; i++) _growing[i] = GrowTicks + GrowLater * (i - lost);
            var changed = lost != _lost;
            _lost = lost;
            for (var i = 0; i < _growing.Length; i++)
            {
                if (_growing[i] == 0) continue;

                _growing[i]--;
                if (_growing[i] == 0) changed = true;
                else Grow(_parts[i], 1f - _growing[i] / (float)GrowTicks, rubble);
            }

            if (changed) ShowParts();
        }

        /// <summary>Whether this part is on the body now.</summary>
        internal bool IsOn(int part) => part >= _lost && _growing[part] == 0;

        private void ShowParts()
        {
            for (var i = 0; i < _parts.Length; i++)
            {
                var isOn = IsOn(i);
                if (_parts[i].Stone.activeSelf != isOn) _parts[i].Stone.SetActive(isOn);
                if (_parts[i].Bare != null && _parts[i].Bare.activeSelf == isOn) _parts[i].Bare.SetActive(!isOn);
            }

            // The hand is the last one.
            _arm.IsWorn = IsOn(_parts.Length - 1);
        }

        private void BreakOff(in Part part, Vector3 push, Rubble rubble, StoneDust dust)
        {
            var middle = transform.position;
            push.y = 0f;
            push = push.normalized;
            foreach (var block in part.Blocks)
            {
                var pose = PoseOf(block);
                var away = pose.position - middle;
                away.y = 0f;
                var velocity = away.normalized * Outward + push * 1.3f + Vector3.up * Upward;
                var size = block.Size;
                if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) >= SplitFrom)
                {
                    var longest = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                    var pieces = Vector3Int.one;
                    pieces[longest] = 2;
                    rubble.Shatter(pose, size, pieces, velocity, 1f, Life, 1f);
                }
                else
                {
                    rubble.Throw(pose, size, velocity, Spin, Life, 1f);
                }

                rubble.Grit(pose.position, away + Vector3.up, 0.9f, 2, 0.045f, 4.5f);
                dust.Blow(pose.position, velocity * 0.25f, 0.55f, 34, 0.3f);
            }
        }

        /// <param name="way">0 is in the floor, 1 on the body. Below 0 it has not started.</param>
        private void Grow(in Part part, float way, Rubble rubble)
        {
            if (way <= 0f) return;

            var shape = 0;
            foreach (var block in part.Blocks)
            {
                var home = PoseOf(block);
                var from = transform.position + (home.position - transform.position) * 1.5f;
                from.y = -0.15f;
                var place = Vector3.Lerp(from, home.position, Mathf.SmoothStep(0f, 1f, way));
                place.y = Mathf.Lerp(from.y, home.position.y, 1f - (1f - way) * (1f - way));
                var turn = Quaternion.Slerp(home.rotation * Quaternion.Euler(140f, 60f, 0f), home.rotation, way * way);
                rubble.Show(shape++, new Pose(place, turn), block.Size, 1f);
            }
        }

        private static Pose PoseOf(in Block block) =>
            new Pose(block.Bone.TransformPoint(block.Place), block.Bone.rotation * block.Turn);
    }
}
