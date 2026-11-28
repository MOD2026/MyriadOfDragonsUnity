using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-476: the 3D Home's building effects share the 150-slot particle cap with the weather. Plain logic: what each chimney and each torch may hold, so weather slots + every effect particle never exceed the cap.</summary>
    public static class EmpireEffectsBudget
    {
        /// <summary>CR-479: how much the ambient light is pulled toward the cool fill colour: nothing at day (dusk 0), the configured strength at full dusk, rising with the existing time of day.</summary>
        public static float CoolFill(float dusk, float strength) => Mathf.Clamp01(dusk) * Mathf.Clamp01(strength);
        public static readonly Color CoolFillColour = new Color(0.55f, 0.68f, 1f, 1f);
        public static Color Cooled(Color ambient, float dusk, float strength) { float m = CoolFill(dusk, strength); return Color.Lerp(ambient, new Color(ambient.r * CoolFillColour.r, ambient.g * CoolFillColour.g, ambient.b * CoolFillColour.b, ambient.a), m); }

        /// <summary>Per-emitter particle limits. The free room is the cap minus the weather's slots; when the wanted totals do not fit, both are scaled by the same factor (at least 1 each while there is room), so the sum stays inside the cap.</summary>
        public static void Allocate(int cap, int weatherSlots, int smokeEmitters, int emberEmitters, int wantSmoke, int wantEmber, out int smoke, out int ember)
        {
            smoke = Mathf.Max(0, wantSmoke); ember = Mathf.Max(0, wantEmber);
            int free = Mathf.Max(0, cap - Mathf.Max(0, weatherSlots));
            int wanted = smokeEmitters * smoke + emberEmitters * ember;
            if (wanted <= free) return;
            if (free == 0 || wanted == 0) { smoke = ember = 0; return; }
            float k = free / (float)wanted;
            smoke = Mathf.FloorToInt(smoke * k); ember = Mathf.FloorToInt(ember * k);
            while (smokeEmitters * smoke + emberEmitters * ember > free) { if (smoke >= ember && smoke > 0) smoke--; else if (ember > 0) ember--; else break; }
        }
    }
}
