using System;

namespace MyriadOfDragons.UI
{
    public struct HomeAmbientDragon
    {
        public bool Active;
        public int SpriteIndex;
        public float X;
        public float Y;
        public float Width;
        public float Alpha;
    }

    /// Pure timing and sampling for Home's decorative ambient layer.
    public sealed class HomeAmbientLogic
    {
        public const int DragonCount = 2;
        public const int DragonFrameCount = 8;
        public const float DragonFrameRate = 10f;
        public const float CloudSpeedNear = 6f;
        public const float CloudSpeedFar = 11f;
        public const float ShaftMinAlpha = 0.14f;
        public const float ShaftMaxAlpha = 0.22f;
        public const float ShaftPeriodSeconds = 8f;

        private readonly HomeAmbientDragon[] _dragons = new HomeAmbientDragon[DragonCount];
        private uint _seed;
        private float _nearCloudOffset;
        private float _farCloudOffset;
        private float _shaftTime;
        private float _spawnTimer;

        public HomeAmbientLogic(uint seed = 0xAE30u) { _seed = seed; _spawnTimer = 6f; }
        public float NearCloudOffset => _nearCloudOffset;
        public float FarCloudOffset => _farCloudOffset;
        public float ShaftAlpha => ShaftMinAlpha + (ShaftMaxAlpha - ShaftMinAlpha) * (0.5f + 0.5f * (float)Math.Sin(_shaftTime * Math.PI * 2d / ShaftPeriodSeconds));
        public HomeAmbientDragon GetDragon(int index) => _dragons[index];

        public void Step(float deltaSeconds, float screenWidth, float screenHeight, bool reducedMotion)
        {
            if (deltaSeconds < 0f) deltaSeconds = 0f;
            if (reducedMotion) return;
            _nearCloudOffset = Wrap(_nearCloudOffset - CloudSpeedNear * deltaSeconds, 1920f);
            _farCloudOffset = Wrap(_farCloudOffset - CloudSpeedFar * deltaSeconds, 1920f);
            _shaftTime += deltaSeconds;
            _spawnTimer -= deltaSeconds;
            if (_spawnTimer <= 0f) { SpawnInactive(screenWidth, screenHeight); _spawnTimer = Range(6f, 20f); }
            for (int i = 0; i < DragonCount; i++)
            {
                if (!_dragons[i].Active) continue;
                HomeAmbientDragon d = _dragons[i];
                d.X += Range(60f, 110f) * deltaSeconds;
                d.Y = d.Y + (float)Math.Sin((d.X + i * 113f) * 0.004f) * 0.25f;
                d.SpriteIndex = (((int)(d.X * DragonFrameRate / 80f)) % DragonFrameCount + DragonFrameCount) % DragonFrameCount;   // X starts off-screen left (negative): a plain % would go negative and index out of range every frame
                if (d.X > screenWidth + d.Width) d.Active = false;
                _dragons[i] = d;
            }
        }

        private void SpawnInactive(float width, float height)
        {
            for (int i = 0; i < DragonCount; i++) if (!_dragons[i].Active)
            {
                bool far = i == 1;
                _dragons[i] = new HomeAmbientDragon { Active = true, SpriteIndex = 0, X = -260f, Y = height * Range(0.08f, 0.45f), Width = far ? 100f : Range(160f, 260f), Alpha = far ? 0.38f : 0.78f };
                return;
            }
        }

        private float Range(float min, float max) { _seed = _seed * 1664525u + 1013904223u; return min + ((_seed & 0x00ffffffu) / 16777215f) * (max - min); }
        private static float Wrap(float value, float width) { while (value < 0f) value += width; while (value >= width) value -= width; return value; }
    }
}
