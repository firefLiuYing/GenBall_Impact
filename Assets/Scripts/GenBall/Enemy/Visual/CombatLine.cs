using UnityEngine;

namespace GenBall.Enemy.Visual
{
    // World space geometry, no colliders. Parent lifetime also covers scene changes.
    internal static class CombatLine
    {
        private static Material _material;
        public static LineRenderer Create(Transform parent, Color color, float width, bool ring = false)
        {
            if (!_material) _material = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
            var line = new GameObject("Combat cue").AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = _material;
            line.useWorldSpace = true;
            line.startColor = line.endColor = color;
            line.widthMultiplier = width;
            line.loop = ring;
            line.positionCount = ring ? 64 : 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        public static void Ring(LineRenderer line, Vector3 center, float radius, Vector3 normal)
        {
            var rotation = Quaternion.FromToRotation(Vector3.up, normal);
            for (int i = 0; i < line.positionCount; i++)
            {
                float a = i * Mathf.PI * 2 / line.positionCount;
                line.SetPosition(i, center + rotation * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius);
            }
        }

        public static void Segment(LineRenderer line, Vector3 start, Vector3 end)
        {
            line.SetPosition(0, start);
            line.SetPosition(1, end);
        }
    }
}
