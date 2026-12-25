using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Where Isolde's plates are while they are away from her, and how they come home whatever happens to her.</summary>
    internal sealed class PlateFormation
    {
        /// <summary>How much of the way is left after a tick when her move was interrupted.</summary>
        private const float ReleasedPerTick = 0.82f;
        private const float AtHome = 0.01f;

        private readonly MagnetPlates _plates;
        private readonly Station[] _stations;

        public PlateFormation(MagnetPlates plates)
        {
            _plates = plates;
            _stations = new Station[plates.Count];
        }

        /// <summary>How far the farthest plate is on its way out, 0 to 1.</summary>
        public float MostOut
        {
            get
            {
                var most = 0f;
                for (var i = 0; i < _stations.Length; i++) most = Mathf.Max(most, _stations[i].Share);
                return most;
            }
        }

        public void Forget()
        {
            for (var i = 0; i < _stations.Length; i++) _stations[i].Share = 0f;
        }

        /// <param name="facing">Where the outer side of the plate looks.</param>
        /// <param name="size">1 is as it is on the body.</param>
        /// <param name="share">0 is at home, 1 is there.</param>
        public void Send(int plate, Vector3 place, Vector3 facing, float size, float share)
        {
            _stations[plate] = new Station { Place = place, Facing = facing, Size = size, Share = share };
            // At once, because lines are drawn between them next.
            if (share > 0f) _plates.Set(plate, place, facing, size, share);
        }

        /// <summary>One tick on the way home.</summary>
        public void Release()
        {
            for (var i = 0; i < _stations.Length; i++)
            {
                ref var station = ref _stations[i];
                station.Share *= ReleasedPerTick;
                if (station.Share < AtHome) station.Share = 0f;
                else _plates.Set(i, station.Place, station.Facing, station.Size, station.Share);
            }
        }

        private struct Station
        {
            public Vector3 Place;
            public Vector3 Facing;
            public float Size;
            public float Share;
        }
    }
}
