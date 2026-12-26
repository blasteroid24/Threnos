using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The floor that rings like a struck bell under the palm: rings of light that run out flat on it, as far as the move
    /// hits, and fade. One quad that allocates nothing.
    /// </summary>
    internal sealed class FloorRing : MonoBehaviour
    {
        private const int Ticks = 40;

        /// <summary>Meters above the floor, so it neither flickers nor floats.</summary>
        private const float Height = 0.015f;

        [SerializeField, Tooltip("A quad, 1 by 1 meter.")] private MeshRenderer _quad;
        [SerializeField] private Color _color = new Color(0.62f, 0.72f, 1f);
        [SerializeField, Tooltip("Meters. The light is gone there.")] private float _size = 3.6f;

        private MaterialPropertyBlock _properties;
        private int _colorId;
        private int _ageId;
        private int _sizeId;
        private int _ticks = Ticks;
        private Vector3 _place;

        /// <summary>The player's own choice: 0 leaves only a faint light, 1 is all of it.</summary>
        public float FlashShare { private get; set; } = 1f;

        public bool IsVisible
        {
            set => _quad.forceRenderingOff = !value;
        }

        /// <summary>Whether anything of it shows now.</summary>
        public bool IsLit => _quad.enabled;

        public void Forget()
        {
            _ticks = Ticks;
            _quad.enabled = false;
        }

        /// <param name="palm">Where the fighter strikes the floor.</param>
        public void Tick(Fight fight, FighterState side, Vector3 palm)
        {
            if (fight.HasNewFrames && side.Action == FighterAction.Attack && StrikesTheFloor(side.Move) &&
                side.JustReached(side.Move.Frames.FirstActiveFrame))
            {
                _ticks = 0;
                _place = new Vector3(palm.x, Height, palm.z);
            }

            if (_ticks >= Ticks)
            {
                _quad.enabled = false;
                return;
            }

            // It also runs on in the freeze of the hit: the sound does not wait.
            _ticks++;
            Show(_ticks / (float)Ticks);
        }

        /// <summary>Draws it once, so the first one of a fight comes without a pause.</summary>
        public void Rehearse()
        {
            _place = transform.position + Vector3.up * Height;
            Show(1f / Ticks);
        }

        private void Show(float age)
        {
            var color = _color;
            color.a = HitEffects.LightLeft(FlashShare);
            _properties.SetColor(_colorId, color);
            _properties.SetFloat(_ageId, age);
            _properties.SetFloat(_sizeId, _size);
            _quad.SetPropertyBlock(_properties);
            _quad.transform.SetPositionAndRotation(_place, Quaternion.Euler(90f, 0f, 0f));
            _quad.transform.localScale = Vector3.one * _size;
            _quad.enabled = true;
        }

        private static bool StrikesTheFloor(MoveData move) => move.Hit.Box.Width >= move.Hit.Box.Reach;

        private void Awake()
        {
            if (_quad == null) throw new MissingReferenceException($"'{name}' has no quad for the ring on the floor.");

            _properties = new MaterialPropertyBlock();
            _colorId = Shader.PropertyToID("_BaseColor");
            _ageId = Shader.PropertyToID("_Age");
            _sizeId = Shader.PropertyToID("_Size");
            _quad.enabled = false;
        }
    }
}
