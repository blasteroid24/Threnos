using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Threnos.Game
{
    /// <summary>
    /// Puts a body into any moment of its clips, at once. AnimationClip.SampleAnimation looks like the simple way to do
    /// this, but for these clips it only works inside the Editor: on a phone the body would never move.
    /// </summary>
    internal sealed class ClipPlayer : IDisposable
    {
        private readonly Dictionary<AnimationClip, int> _inputs = new Dictionary<AnimationClip, int>();
        private readonly List<AnimationClipPlayable> _clips = new List<AnimationClipPlayable>();
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private int _own;
        private int _shown;

        /// <param name="clips">Everything it will ever show, so nothing has to be prepared during a fight.</param>
        public ClipPlayer(Animator animator, IEnumerable<AnimationClip> clips)
        {
            _graph = PlayableGraph.Create(nameof(ClipPlayer));
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            foreach (var clip in clips)
            {
                if (_inputs.TryAdd(clip, _clips.Count)) _clips.Add(AnimationClipPlayable.Create(_graph, clip));
            }

            _own = _clips.Count;
            _mixer = AnimationMixerPlayable.Create(_graph, _clips.Count);
            for (var i = 0; i < _clips.Count; i++) _graph.Connect(_clips[i], 0, _mixer, i);
            AnimationPlayableOutput.Create(_graph, nameof(ClipPlayer), animator).SetSourcePlayable(_mixer);
        }

        /// <summary>One more clip, for somebody who meets another opponent. Not during a fight.</summary>
        public void Add(AnimationClip clip)
        {
            if (!_inputs.TryAdd(clip, _clips.Count)) return;

            _clips.Add(AnimationClipPlayable.Create(_graph, clip));
            _mixer.SetInputCount(_clips.Count);
            _graph.Connect(_clips[^1], 0, _mixer, _clips.Count - 1);
        }

        /// <summary>Lets go of every clip that was added later, or they would stay in the memory. Whoever shows one of them has to
        /// show something else next.</summary>
        public void RemoveAdded()
        {
            for (var i = _clips.Count - 1; i >= _own; i--)
            {
                _inputs.Remove(_clips[i].GetAnimationClip());
                _graph.Disconnect(_mixer, i);
                _clips[i].Destroy();
                _clips.RemoveAt(i);
            }

            _mixer.SetInputCount(_own);
            if (_shown >= _own) _shown = 0;
        }

        public void Show(AnimationClip clip, float seconds)
        {
            if (!_inputs.TryGetValue(clip, out var input))
                throw new ArgumentException($"The clip '{clip.name}' was not prepared.", nameof(clip));

            _mixer.SetInputWeight(_shown, 0f);
            _mixer.SetInputWeight(input, 1f);
            _shown = input;
            _clips[input].SetTime(seconds);
            _graph.Evaluate();
        }

        public void Dispose()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
