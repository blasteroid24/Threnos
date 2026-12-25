using System.Collections.Generic;
using Threnos.Combat;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Hand-made poses that stand in until Marrow has a real model and animation. They only show a move; its
    /// timing and reach come from the fighter's data file.
    /// </summary>
    [NoAutoStaticsCleanup]
    internal static class PlaceholderPoses
    {
        public static readonly PlaceholderPose Stance = new PlaceholderPose
        {
            Hips = new Vector3(0f, 0.9f, 0f),
            Spine = new Vector3(0f, 1f, 0.1f),
            HipTwist = 30f,
            ShoulderTwist = 38f,
            LeftHand = new Vector3(-0.06f, 1.4f, 0.46f),
            RightHand = new Vector3(0.1f, 1.38f, 0.26f),
            LeftElbow = new Vector3(-0.35f, -1f, 0f),
            RightElbow = new Vector3(0.45f, -1f, 0f),
            LeftFoot = new Vector3(-0.1f, 0.08f, 0.26f),
            RightFoot = new Vector3(0.14f, 0.08f, -0.26f),
            LeftKnee = new Vector3(-0.1f, 0f, 1f),
            RightKnee = new Vector3(0.35f, 0f, 1f),
        };

        public static readonly PlaceholderPose Guard = With(Stance, (ref PlaceholderPose pose) =>
        {
            pose.Hips = new Vector3(0f, 0.86f, -0.04f);
            pose.LeftHand = new Vector3(-0.05f, 1.6f, 0.3f);
            pose.RightHand = new Vector3(0.1f, 1.58f, 0.26f);
        });

        private static readonly PlaceholderPose HitHigh = With(Stance, (ref PlaceholderPose pose) =>
        {
            pose.Hips = new Vector3(0f, 0.87f, -0.1f);
            pose.Spine = new Vector3(0.1f, 1f, -0.34f);
            pose.ShoulderTwist = 12f;
            pose.HeadBack = 34f;
            pose.LeftHand = new Vector3(-0.22f, 1.22f, 0.32f);
            pose.RightHand = new Vector3(0.32f, 1.16f, 0.18f);
            pose.RightFoot = new Vector3(0.16f, 0.08f, -0.4f);
        });

        private static readonly PlaceholderPose HitBody = With(Stance, (ref PlaceholderPose pose) =>
        {
            pose.Hips = new Vector3(0f, 0.8f, -0.24f);
            pose.Spine = new Vector3(0f, 1f, 0.62f);
            pose.HeadBack = -24f;
            pose.LeftHand = new Vector3(-0.12f, 1.02f, 0.3f);
            pose.RightHand = new Vector3(0.14f, 0.98f, 0.26f);
            pose.LeftFoot = new Vector3(-0.12f, 0.08f, 0.2f);
            pose.RightFoot = new Vector3(0.18f, 0.08f, -0.42f);
        });

        private static readonly PlaceholderPose HitLeg = With(Stance, (ref PlaceholderPose pose) =>
        {
            pose.Hips = new Vector3(0.05f, 0.76f, -0.06f);
            pose.Spine = new Vector3(-0.16f, 1f, 0.34f);
            pose.HeadBack = -14f;
            pose.LeftHand = new Vector3(-0.2f, 1.14f, 0.4f);
            pose.RightHand = new Vector3(0.24f, 1.2f, 0.24f);
            pose.LeftFoot = new Vector3(-0.02f, 0.1f, 0.12f);
        });

        /// <summary>Both forearms in front of the face, pushed onto the back foot.</summary>
        public static readonly PlaceholderPose BlockHit = With(Guard, (ref PlaceholderPose pose) =>
        {
            pose.Hips = new Vector3(0f, 0.8f, -0.16f);
            pose.Spine = new Vector3(0f, 1f, 0.04f);
            pose.ShoulderTwist = 14f;
            pose.HeadBack = -12f;
            pose.LeftHand = new Vector3(0.06f, 1.5f, 0.24f);
            pose.RightHand = new Vector3(-0.05f, 1.46f, 0.28f);
            pose.RightFoot = new Vector3(0.16f, 0.08f, -0.42f);
        });

        /// <summary>Still on its feet, but only just: held by a finisher.</summary>
        public static readonly PlaceholderPose Dazed = With(Stance, (ref PlaceholderPose pose) =>
        {
            pose.Hips = new Vector3(0f, 0.82f, -0.04f);
            pose.Spine = new Vector3(0.05f, 1f, 0.24f);
            pose.HeadBack = -28f;
            pose.LeftHand = new Vector3(-0.3f, 0.84f, 0.2f);
            pose.RightHand = new Vector3(0.32f, 0.8f, 0.12f);
            pose.OpenHands = 0.7f;
        });

        /// <summary>Flat on the back. The whole figure is tipped over, so here "up" is along the floor.</summary>
        public static readonly PlaceholderPose Lying = new PlaceholderPose
        {
            Hips = new Vector3(0f, 0.88f, 0f),
            Spine = new Vector3(0.05f, 1f, -0.02f),
            LeftHand = new Vector3(-0.66f, 1.2f, -0.07f),
            RightHand = new Vector3(0.52f, 0.92f, -0.07f),
            LeftElbow = new Vector3(-0.2f, -0.5f, -1f),
            RightElbow = new Vector3(0.4f, -0.3f, -1f),
            LeftFoot = new Vector3(-0.22f, 0.05f, -0.04f),
            RightFoot = new Vector3(0.2f, 0.12f, -0.04f),
            LeftKnee = new Vector3(-1f, 0f, 0.8f),
            RightKnee = new Vector3(1f, 0f, 0.8f),
            OpenHands = 0.8f,
        };

        /// <summary>On the way up: low, one hand near the floor.</summary>
        public static readonly PlaceholderPose Crouch = With(Stance, (ref PlaceholderPose pose) =>
        {
            pose.Hips = new Vector3(0f, 0.5f, -0.12f);
            pose.Spine = new Vector3(0f, 1f, 0.5f);
            pose.HeadBack = 14f;
            pose.LeftHand = new Vector3(-0.14f, 0.86f, 0.42f);
            pose.RightHand = new Vector3(0.36f, 0.4f, 0.1f);
        });

        public static readonly PlaceholderPose DummyStand = new PlaceholderPose
        {
            Hips = new Vector3(0f, 1f, 0f),
            Spine = new Vector3(0f, 1f, 0f),
            LeftHand = new Vector3(-0.32f, 1f, 0.06f),
            RightHand = new Vector3(0.32f, 1f, 0.06f),
            LeftElbow = new Vector3(-0.4f, 0f, -1f),
            RightElbow = new Vector3(0.4f, 0f, -1f),
            LeftFoot = new Vector3(-0.13f, 0.08f, 0f),
            RightFoot = new Vector3(0.13f, 0.08f, 0f),
            LeftKnee = Vector3.forward,
            RightKnee = Vector3.forward,
        };

        // Strikes above this height meet the head, and below the other one the legs. In millimeters.
        private const int HeadHeight = 1300;
        private const int LegHeight = 700;

        /// <summary>How a body looks when this hit it.</summary>
        /// <param name="strength">1 for a heavy hit.</param>
        public static PlaceholderPose HitBy(HitBox box, float strength)
        {
            var height = (box.Bottom + box.Top) / 2;
            var pose = height >= HeadHeight ? HitHigh : height >= LegHeight ? HitBody : HitLeg;
            return PlaceholderPose.Blend(Stance, pose, strength);
        }

        /// <summary>The recoil from one strike of a finisher. They come from all around, so they differ.</summary>
        public static PlaceholderPose CaughtBy(int strike)
        {
            var pose = strike % 2 == 0 ? HitHigh : HitBody;
            pose.ShoulderTwist += strike % 4 < 2 ? -26f : 26f;
            return pose;
        }

        private static readonly Dictionary<string, PlaceholderStrike> Strikes = new Dictionary<string, PlaceholderStrike>
        {
            ["jab"] = new PlaceholderStrike(
                StrikeLimb.LeftHand,
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips.z = -0.03f;
                    pose.ShoulderTwist = 22f;
                    pose.LeftHand = new Vector3(-0.1f, 1.4f, 0.32f);
                }),
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips.z = 0.12f;
                    pose.Spine.z = 0.18f;
                    pose.ShoulderTwist = 68f;
                    pose.LeftHand = new Vector3(0f, 1.48f, 0.9f);
                    pose.LeftFoot.z = 0.36f;
                })),
            ["cross"] = new PlaceholderStrike(
                StrikeLimb.RightHand,
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.ShoulderTwist = 58f;
                    pose.RightHand = new Vector3(0.18f, 1.36f, 0.08f);
                }),
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips.z = 0.17f;
                    pose.Spine.z = 0.2f;
                    pose.HipTwist = -25f;
                    pose.ShoulderTwist = -58f;
                    pose.RightHand = new Vector3(0f, 1.48f, 0.95f);
                    pose.LeftHand = new Vector3(-0.12f, 1.42f, 0.24f);
                    pose.LeftFoot.z = 0.36f;
                    pose.RightFoot = new Vector3(0.12f, 0.14f, -0.18f);
                })),
            ["elbow"] = new PlaceholderStrike(
                StrikeLimb.LeftElbow,
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.HipTwist = -20f;
                    pose.ShoulderTwist = -45f;
                    pose.LeftHand = new Vector3(-0.16f, 1.42f, 0.2f);
                    pose.LeftElbow = new Vector3(-1f, 0.2f, 0f);
                }),
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips.z = 0.18f;
                    pose.Spine.z = 0.18f;
                    pose.ShoulderTwist = 78f;
                    pose.HipTwist = 45f;
                    pose.LeftHand = new Vector3(0.14f, 1.44f, 0.36f);
                    pose.LeftElbow = new Vector3(-0.2f, 0.15f, 1f);
                    pose.LeftFoot.z = 0.36f;
                })),
            ["low-kick"] = new PlaceholderStrike(
                StrikeLimb.RightFoot,
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.HipTwist = 45f;
                    pose.RightFoot = new Vector3(0.26f, 0.3f, -0.36f);
                    pose.LeftFoot = new Vector3(-0.06f, 0.08f, 0.1f);
                }),
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips = new Vector3(0f, 0.88f, 0.08f);
                    pose.Spine.z = -0.12f;
                    pose.HipTwist = -45f;
                    pose.ShoulderTwist = 12f;
                    pose.RightFoot = new Vector3(0f, 0.42f, 0.9f);
                    pose.LeftFoot = new Vector3(-0.06f, 0.08f, 0.06f);
                    pose.RightHand = new Vector3(0.3f, 1.12f, -0.05f);
                })),
            ["knee"] = new PlaceholderStrike(
                StrikeLimb.RightKnee,
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.LeftHand = new Vector3(-0.12f, 1.52f, 0.5f);
                    pose.RightHand = new Vector3(0.12f, 1.52f, 0.46f);
                    pose.LeftFoot = new Vector3(-0.06f, 0.08f, 0.14f);
                    pose.RightFoot = new Vector3(0.14f, 0.3f, -0.2f);
                }),
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips = new Vector3(0f, 0.95f, 0.18f);
                    pose.Spine.z = -0.2f;
                    pose.HipTwist = -25f;
                    pose.ShoulderTwist = 0f;
                    pose.LeftHand = new Vector3(-0.16f, 1.12f, 0.34f);
                    pose.RightHand = new Vector3(0.16f, 1.12f, 0.3f);
                    pose.LeftFoot = new Vector3(-0.06f, 0.1f, 0.06f);
                    pose.RightFoot = new Vector3(0.06f, 0.6f, 0.46f);
                    pose.RightKnee = new Vector3(0f, 0.5f, 1f);
                })),
            ["spinning-back-kick"] = new PlaceholderStrike(
                StrikeLimb.RightFoot,
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Turn = 125f;
                    pose.Hips = new Vector3(0f, 0.86f, 0f);
                    pose.HipTwist = 0f;
                    pose.ShoulderTwist = 25f;
                    pose.LeftFoot = new Vector3(-0.05f, 0.08f, 0f);
                    pose.RightFoot = new Vector3(0.1f, 0.5f, 0.04f);
                    pose.RightKnee = Vector3.forward;
                }),
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Turn = 180f;
                    pose.Hips = new Vector3(0f, 0.92f, -0.14f);
                    pose.Spine = new Vector3(0f, 1f, 0.75f);
                    pose.HipTwist = 0f;
                    pose.ShoulderTwist = 35f;
                    pose.LeftHand = new Vector3(-0.12f, 1.25f, 0.5f);
                    pose.RightHand = new Vector3(0.2f, 1.1f, 0.3f);
                    pose.LeftFoot = new Vector3(-0.05f, 0.08f, 0f);
                    pose.RightFoot = new Vector3(0.05f, 1.12f, -1.1f);
                    pose.RightKnee = new Vector3(0f, -1f, 0.2f);
                }),
                endTurn: 360f),
            ["palm"] = new PlaceholderStrike(
                StrikeLimb.RightHand,
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips = new Vector3(0f, 0.84f, -0.08f);
                    pose.HipTwist = 10f;
                    pose.ShoulderTwist = 0f;
                    pose.OpenHands = 1f;
                    pose.LeftHand = new Vector3(-0.2f, 1.12f, 0.08f);
                    pose.RightHand = new Vector3(0.2f, 1.12f, 0.08f);
                    pose.LeftElbow = new Vector3(-0.5f, -0.2f, -1f);
                    pose.RightElbow = new Vector3(0.5f, -0.2f, -1f);
                }),
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips = new Vector3(0f, 0.86f, 0.24f);
                    pose.Spine.z = 0.22f;
                    pose.HipTwist = 0f;
                    pose.ShoulderTwist = 0f;
                    pose.OpenHands = 1f;
                    pose.LeftHand = new Vector3(-0.08f, 1.34f, 0.9f);
                    pose.RightHand = new Vector3(0.08f, 1.22f, 0.9f);
                    pose.LeftFoot.z = 0.48f;
                    pose.RightFoot = new Vector3(0.14f, 0.12f, -0.34f);
                })),
            ["needle-step"] = new PlaceholderStrike(
                StrikeLimb.RightHand,
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips = new Vector3(0f, 0.7f, -0.05f);
                    pose.Spine.z = 0.45f;
                    pose.ShoulderTwist = 65f;
                    pose.RightHand = new Vector3(0.24f, 1.02f, -0.12f);
                    pose.LeftFoot.z = 0.4f;
                    pose.RightFoot = new Vector3(0.16f, 0.12f, -0.4f);
                }),
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips = new Vector3(0f, 0.8f, 0.12f);
                    pose.Spine.z = 0.25f;
                    pose.HipTwist = -30f;
                    pose.ShoulderTwist = -65f;
                    pose.RightHand = new Vector3(0f, 1.25f, 0.95f);
                    pose.LeftHand = new Vector3(-0.35f, 1.3f, -0.2f);
                    pose.LeftFoot.z = 0.44f;
                    pose.RightFoot = new Vector3(0.14f, 0.14f, -0.34f);
                })),
            ["resonance"] = new PlaceholderStrike(
                StrikeLimb.RightHand,
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips.y = 0.92f;
                    pose.Spine.z = 0f;
                    pose.ShoulderTwist = -10f;
                    pose.OpenHands = 0.7f;
                    pose.RightHand = new Vector3(0.22f, 1.82f, 0.2f);
                    pose.RightElbow = new Vector3(1f, 0f, 0.4f);
                    pose.LeftHand = new Vector3(-0.22f, 1.05f, 0.18f);
                }),
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips.y = 0.88f;
                    pose.Spine.z = 0.06f;
                    pose.ShoulderTwist = -25f;
                    pose.RightHand = new Vector3(0.12f, 1.62f, 0.55f);
                    pose.RightElbow = new Vector3(1f, -0.4f, 0f);
                    pose.LeftHand = new Vector3(-0.22f, 1.05f, 0.12f);
                })),
            ["last-chord"] = new PlaceholderStrike(
                StrikeLimb.RightHand,
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips = new Vector3(0f, 0.8f, -0.06f);
                    pose.ShoulderTwist = 65f;
                    pose.RightHand = new Vector3(0.24f, 1.02f, -0.12f);
                }),
                With(Stance, (ref PlaceholderPose pose) =>
                {
                    pose.Hips = new Vector3(0f, 0.86f, 0.2f);
                    pose.Spine.z = 0.16f;
                    pose.HipTwist = -25f;
                    pose.ShoulderTwist = -58f;
                    pose.RightHand = new Vector3(0f, 1.45f, 0.92f);
                    pose.LeftFoot.z = 0.42f;
                })),
        };

        /// <summary>Marrow after the finisher's last strike: back turned, listening.</summary>
        public static readonly PlaceholderPose Listening = With(Stance, (ref PlaceholderPose pose) =>
        {
            pose.Turn = 180f;
            pose.Hips.y = 0.95f;
            pose.Spine.z = 0f;
            pose.HipTwist = 0f;
            pose.ShoulderTwist = 0f;
            pose.OpenHands = 1f;
            pose.LeftHand = new Vector3(-0.27f, 0.95f, 0.04f);
            pose.RightHand = new Vector3(0.14f, 1.62f, 0.2f);
            pose.LeftElbow = new Vector3(-0.4f, 0f, -1f);
            pose.LeftFoot = new Vector3(-0.1f, 0.08f, 0.06f);
            pose.RightFoot = new Vector3(0.1f, 0.08f, -0.06f);
        });

        /// <summary>These moves are captured, so a body without clips only borrows the closest poses. The limb is their own.</summary>
        private static readonly Dictionary<string, PlaceholderStrike> Borrowed = new Dictionary<string, PlaceholderStrike>
        {
            ["uppercut"] = Borrow("jab", StrikeLimb.LeftHand),
            ["rising-elbow"] = Borrow("elbow", StrikeLimb.LeftElbow),
            ["sky-uppercut"] = Borrow("cross", StrikeLimb.RightHand),
            ["leg-sweep"] = Borrow("low-kick", StrikeLimb.RightFoot),
            ["tail-kick"] = Borrow("low-kick", StrikeLimb.RightFoot),
            ["hurricane-kick"] = Borrow("spinning-back-kick", StrikeLimb.LeftFoot),
            ["flying-kick"] = Borrow("spinning-back-kick", StrikeLimb.LeftFoot),
            ["falling-bell"] = Borrow("palm", StrikeLimb.RightHand),
            ["lead-jab"] = Borrow("jab", StrikeLimb.LeftHand),
            ["hook"] = Borrow("cross", StrikeLimb.RightHand),
            ["short-elbow"] = Borrow("elbow", StrikeLimb.RightElbow),
            ["side-kick"] = Borrow("low-kick", StrikeLimb.RightFoot),
            ["crescent-kick"] = Borrow("low-kick", StrikeLimb.RightFoot),
            ["lunging-kick"] = Borrow("low-kick", StrikeLimb.LeftFoot),
            ["quick-jab"] = Borrow("jab", StrikeLimb.LeftHand),
            ["left-hook"] = Borrow("jab", StrikeLimb.LeftHand),
            ["iron-cross"] = Borrow("cross", StrikeLimb.RightHand),
            ["high-kick"] = Borrow("spinning-back-kick", StrikeLimb.LeftFoot),
            ["heel-wheel"] = Borrow("spinning-back-kick", StrikeLimb.RightFoot),
            ["spin-kick"] = Borrow("spinning-back-kick", StrikeLimb.LeftFoot),
            ["iron-uppercut"] = Borrow("cross", StrikeLimb.RightHand),
            ["answer"] = Borrow("palm", StrikeLimb.RightHand),
            ["still-water"] = Borrow("palm", StrikeLimb.RightHand),
            ["ground-toll"] = Borrow("palm", StrikeLimb.RightHand),
            ["full-moon"] = Borrow("palm", StrikeLimb.RightHand),
            ["straight-jab"] = Borrow("jab", StrikeLimb.LeftHand),
            ["riveter"] = Borrow("cross", StrikeLimb.RightHand),
            ["rivet-kick"] = Borrow("spinning-back-kick", StrikeLimb.RightFoot),
            ["hammer-heel"] = Borrow("spinning-back-kick", StrikeLimb.RightFoot),
            ["crane-kick"] = Borrow("spinning-back-kick", StrikeLimb.LeftFoot),
            ["drop-kick"] = Borrow("spinning-back-kick", StrikeLimb.RightFoot),
            ["rising-knee"] = Borrow("knee", StrikeLimb.RightKnee),
            ["low-sweep"] = Borrow("low-kick", StrikeLimb.RightFoot),
            ["recall"] = Borrow("palm", StrikeLimb.RightHand),
            ["dead-drop"] = Borrow("knee", StrikeLimb.RightFoot),
            ["railshot"] = Borrow("knee", StrikeLimb.RightKnee),
            ["grounded"] = Borrow("palm", StrikeLimb.RightHand),
            ["stone-cross"] = Borrow("cross", StrikeLimb.RightHand),
            ["headbutt"] = Borrow("elbow", StrikeLimb.Head),
            ["boot"] = Borrow("low-kick", StrikeLimb.RightFoot),
            ["stomp"] = Borrow("low-kick", StrikeLimb.RightFoot),
            ["shoulder-charge"] = Borrow("cross", StrikeLimb.RightShoulder),
            ["slam"] = Borrow("palm", StrikeLimb.LeftHand),
            ["over-shoulder"] = Borrow("palm", StrikeLimb.LeftHand),
            ["two-stones"] = Borrow("jab", StrikeLimb.LeftHand),
            ["boulder"] = Borrow("palm", StrikeLimb.RightHand),
            ["last-arch"] = Borrow("palm", StrikeLimb.LeftHand),
            ["quick-hand"] = Borrow("jab", StrikeLimb.LeftHand),
            ["back-hand"] = Borrow("palm", StrikeLimb.RightHand),
            ["turning-elbow"] = Borrow("elbow", StrikeLimb.LeftElbow),
            ["wheel-kick"] = Borrow("spinning-back-kick", StrikeLimb.LeftFoot),
            ["push-kick"] = Borrow("low-kick", StrikeLimb.RightFoot),
            ["leaping-kick"] = Borrow("spinning-back-kick", StrikeLimb.LeftFoot),
            ["rising-palm"] = Borrow("palm", StrikeLimb.RightHand),
            ["fold"] = Borrow("palm", StrikeLimb.RightHand),
            ["swap"] = Borrow("palm", StrikeLimb.RightHand),
            ["paper-blades"] = Borrow("palm", StrikeLimb.RightHand),
            ["thousand-folds"] = Borrow("palm", StrikeLimb.RightHand),
        };

        private static readonly string[] FinisherMoves = { "jab", "cross", "elbow", "knee", "palm" };

        private delegate void Change(ref PlaceholderPose pose);

        /// <summary>A move without poses of its own borrows the jab's, so new data can be tested at once.</summary>
        public static PlaceholderStrike StrikeFor(string moveId) =>
            Strikes.TryGetValue(moveId, out var strike) || Borrowed.TryGetValue(moveId, out strike) ? strike : Strikes["jab"];

        /// <summary>The strike poses a finisher goes through, one per strike.</summary>
        public static PlaceholderStrike FinisherStrike(int index) =>
            Strikes[FinisherMoves[index % FinisherMoves.Length]];

        private static PlaceholderStrike Borrow(string moveId, StrikeLimb limb)
        {
            var strike = Strikes[moveId];
            return new PlaceholderStrike(limb, strike.WindUp, strike.Strike, strike.EndTurn);
        }

        private static PlaceholderPose With(PlaceholderPose pose, Change change)
        {
            change(ref pose);
            return pose;
        }
    }
}
