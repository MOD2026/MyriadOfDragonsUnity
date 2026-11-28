using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    public struct AmbientWalker
    {
        public int RouteIndex;
        public float Distance;
        public float Speed;
        public float Pause;
        public float Facing;
        public float Bob;
    }

    /// <summary>Deterministic tiny road walkers. The presenter maps Position to the existing standee sprite layer.</summary>
    public sealed class EmpireWalkerField
    {
        public readonly AmbientWalker[] Walkers;
        private readonly Vector2[][] _routes;
        private readonly System.Random _random;

        public EmpireWalkerField(Vector2[][] routes, int count, int seed)
        {
            _routes = routes ?? new Vector2[0][];
            _random = new System.Random(seed);
            Walkers = new AmbientWalker[Mathf.Clamp(count, 10, 14)];
            for (int i = 0; i < Walkers.Length; i++) Walkers[i] = NewWalker(i);
        }

        private AmbientWalker NewWalker(int i) => new AmbientWalker
        {
            RouteIndex = _routes.Length == 0 ? 0 : i % _routes.Length,
            Distance = (i + 1f) / (Walkers.Length + 1f),
            Speed = 18f + (float)_random.NextDouble() * 10f,
            Pause = (float)_random.NextDouble() * 1.8f,
            Facing = 1f,
        };

        public Vector2 Position(int index)
        {
            if (index < 0 || index >= Walkers.Length || _routes.Length == 0) return Vector2.zero;
            Vector2[] route = _routes[Walkers[index].RouteIndex];
            if (route == null || route.Length == 0) return Vector2.zero;
            float t = Mathf.Clamp01(Walkers[index].Distance);
            float scaled = t * (route.Length - 1); int a = Mathf.FloorToInt(scaled); int b = Mathf.Min(a + 1, route.Length - 1);
            return Vector2.Lerp(route[a], route[b], scaled - a) + Vector2.up * (Mathf.Sin(Walkers[index].Bob) * 2f);
        }

        public void Update(float dt)
        {
            for (int i = 0; i < Walkers.Length; i++)
            {
                AmbientWalker w = Walkers[i];
                if (w.Pause > 0f) w.Pause -= dt;
                else
                {
                    float old = w.Distance; w.Distance += dt * w.Speed / 1000f;
                    w.Facing = w.Distance >= old ? 1f : -1f; w.Bob += dt * 7f;
                    if (w.Distance >= 1f) { w.Distance = 0f; w.Pause = 0.8f + (float)_random.NextDouble() * 1.6f; }
                }
                Walkers[i] = w;
            }
        }
    }

    /// <summary>
    /// CR-67: the plain, testable engine of the Empire's AMBIENT LAYER (torch flames, fog drift, waterfall glints on the terrain). No Unity scene objects: it only decides WHEN each
    /// ambient spot should play (<see cref="Tick"/>); the presenter plays the strip through <see cref="SpriteStrip"/> (AE-21's sheets once approved) or shows the spot's static
    /// fallback while the sheet is missing. The default spot table is EMPTY on purpose: positions and sheet names come with AE-21 (<see cref="Configure"/>), so nothing is drawn at a
    /// guessed place today. Off entirely under Reduced Motion (the presenter never calls Tick then).
    /// </summary>
    public sealed class EmpireAmbientEngine
    {
        public struct Spot
        {
            public string SheetBase;      // SpriteStrip effect base name (UI/VFX/Sheets/<SheetBase>_sheet_8)
            public Vector2 TerrainPos;    // native terrain pixels (top-left origin, 5760 x 3240)
            public float Size;            // on-screen px at DETAIL zoom
            public float Fps;             // 12-16
            public float PeriodSeconds;   // how often the strip plays again (the strip itself is 8 / fps long)
            public float StartOffset;     // seconds before the first play (spreads the spots out)
            public bool FlipX;            // CR-82: east-bound walkers reuse the West strip mirrored horizontally (negative x scale)
        }

        private Spot[] _spots = new Spot[0];
        private float[] _timers = new float[0];

        public int Count => _spots.Length;
        public Spot SpotAt(int i) => _spots[i];

        public void Configure(IEnumerable<Spot> spots)
        {
            _spots = new List<Spot>(spots ?? new Spot[0]).ToArray();
            _timers = new float[_spots.Length];
            for (int i = 0; i < _spots.Length; i++) _timers[i] = _spots[i].StartOffset;
        }

        /// <summary>Advances every spot's timer by <paramref name="deltaSeconds"/> and returns the indices that are due to play now (each timer restarts at its period).</summary>
        public List<int> Tick(float deltaSeconds)
        {
            var due = new List<int>();
            for (int i = 0; i < _spots.Length; i++)
            {
                _timers[i] -= deltaSeconds;
                if (_timers[i] > 0f) continue;
                due.Add(i);
                _timers[i] += Mathf.Max(SpriteStrip.Duration(SpriteStrip.DefaultFrames, _spots[i].Fps), _spots[i].PeriodSeconds);
            }
            return due;
        }
    }
}
