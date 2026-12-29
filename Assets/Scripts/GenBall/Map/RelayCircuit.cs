using GenBall.Enemy;
using GenBall.Enemy.Visual;
using UnityEngine;

namespace GenBall.Map
{
    // One circuit per loaded range. The two outer passages always stay open.
    public sealed class RelayCircuit
    {
        public const float Radius = 1.45f;
        private static readonly Color Live = new(.14f, .83f, 1);
        private static readonly Color Locked = new(1, .34f, .06f);
        private static readonly Color Ready = new(1, .86f, .12f);
        private readonly RelayRange _range;
        private readonly Transform _root, _handle;
        private readonly GameObject _shutter, _rail, _beacon;
        private readonly LineRenderer _lock;
        private string _caption;
        private float _until;

        public bool Open => !_shutter.activeSelf;
        public bool Unlocked { get; private set; }
        public string Caption => Time.time < _until ? _caption : null;

        public RelayCircuit(RelayRange range)
        {
            _range = range;
            _root = Group("B • Circuit", range.transform);
            _rail = Group("Discharge", _root).gameObject;
            BuildTrack();
            var door = range.Shutter;
            _shutter = Block("Acid shutter", door.center, door.size);
            var face = door.center - Vector3.forward * .23f;
            foreach (int side in new[] { -1, 1 })
            {
                Block("Wing", door.center + Vector3.right * (side * 3.5f), new Vector3(4, 4, .4f));
                for (int i = 0; i < 3; i++)
                {
                    Chevron(_shutter.transform, face + Vector3.right * (side * (2.4f + i * .88f)),
                        Vector3.right * side, Vector3.up, Ready);
                }
                var post = face + Vector3.right * (side * 1.42f);
                Stripe(_shutter.transform, post - Vector3.up * 2, post + Vector3.up * 2, AcidPool.Tint);
            }

            for (int i = -1; i <= 1; i++)
                Chevron(_shutter.transform, face + Vector3.up * i * .76f, Vector3.down, Vector3.right, AcidPool.Tint);
            var p = range.lever;
            Block("Breaker", p, new Vector3(1.6f, p.y * 2, .5f));
            Block("Foot guard", new Vector3(p.x, .43f, p.z - .55f), new Vector3(1.8f, .86f, .68f));
            _handle = Group("Switch", _root);
            _handle.position = p - Vector3.forward * .3f;
            _handle.localRotation = Quaternion.Euler(45, 0, 0);
            foreach (int side in new[] { -1, 1 })
            {
                var arm = Vector3.right * (.36f * side);
                LocalBar(_handle, arm, arm - Vector3.forward * .48f, Color.white, .075f);
            }
            LocalBar(_handle, new Vector3(-.46f, 0, -.48f), new Vector3(.46f, 0, -.48f), Ready, .14f);
            _lock = Stripe(_root, p + new Vector3(-.71f, 1, -.28f), p + new Vector3(.71f, 1, -.28f), Locked, .14f);
            _beacon = Group("Power", _root).gameObject;
            for (int i = 0; i < 3; i++)
                Chevron(_beacon.transform, p + Vector3.up * (1.8f + i * .75f), Vector3.down, Vector3.right, Ready);
            _beacon.SetActive(false);
        }

        public static bool Crosses(Vector3 start, Vector3 end, Vector3 center)
        {
            if (start.z == end.z) return false;
            float t = (center.z - start.z) / (end.z - start.z);
            return t >= 0 && t <= 1 && (Vector3.Lerp(start, end, t) - center).sqrMagnitude <= Radius * Radius;
        }

        public bool Near(Vector3 position) => (position - _range.lever).sqrMagnitude <= 2.5f * 2.5f;

        public void Corrode(Vector3 center, float radius)
        {
            if (Open || _range.Shutter.SqrDistance(center) > radius * radius) return;
            _shutter.SetActive(false);
            Say("酸液已溶穿闸板 · 中路畅通");
        }

        public void Pulse(int hits)
        {
            var track = _range.track;
            var flash = Group("Pulse", _rail.transform);
            for (int i = 0; i <= 12; i++)
            {
                float z = Mathf.Lerp(track.min.z, track.max.z, i / 12f);
                Stripe(flash, new Vector3(track.min.x, .14f, z), new Vector3(track.max.x, .14f, z),
                    i % 2 == 0 ? Color.white : Live, .17f);
            }
            Object.Destroy(flash.gameObject, .36f);
            Say(hits == 0 ? "放电落空 · 等球群进入蓝轨" : $"轨道放电 · 命中 {hits} 只");
        }

        public void Unlock()
        {
            Unlocked = true;
            _lock.startColor = _lock.endColor = Ready;
            _beacon.SetActive(true);
            Say("「最后一道锁开了。去切断主电源。」");
        }

        public System.Collections.IEnumerator ShutDown()
        {
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < .28f)
            {
                float angle = Mathf.SmoothStep(45, -45, (Time.unscaledTime - start) / .28f);
                _handle.localRotation = Quaternion.Euler(angle, 0, 0);
                yield return null;
            }
            _handle.localRotation = Quaternion.Euler(-45, 0, 0);
            _beacon.SetActive(false);
            _rail.SetActive(false);
            _lock.enabled = false;
            if (_range.endSignals != null)
                foreach (var signal in _range.endSignals) signal.sharedMaterial = _range.casing;
        }

        public void Say(string line)
        {
            _caption = line;
            _until = Time.time + 3.5f;
        }

        private void BuildTrack()
        {
            var parent = _rail.transform;
            CombatLine.Ring(CombatLine.Create(parent, Live, .075f, true), _range.Ring, Radius, Vector3.forward);
            var track = _range.track;
            foreach (int side in new[] { -1, 1 })
            {
                var start = new Vector3(track.center.x + side * track.extents.x, .045f, track.min.z);
                Stripe(parent, start, start + Vector3.forward * track.size.z, Live);
                for (int i = 0; i <= 10; i++)
                {
                    var a = start + Vector3.forward * (track.size.z * i / 10);
                    Stripe(parent, a, a - Vector3.right * (.31f * side), Live, .052f);
                }
            }
        }

        private GameObject Block(string name, Vector3 position, Vector3 size)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.transform.SetParent(_root, false);
            block.name = name;
            block.transform.position = position;
            block.transform.localScale = size;
            block.GetComponent<Renderer>().sharedMaterial = _range.casing;
            return block;
        }

        private static Transform Group(string name, Transform parent)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static LineRenderer Stripe(Transform parent, Vector3 a, Vector3 b, Color color, float width = .1f)
        {
            var stripe = CombatLine.Create(parent, color, width);
            CombatLine.Segment(stripe, a, b);
            return stripe;
        }

        private static void LocalBar(Transform parent, Vector3 a, Vector3 b, Color color, float width)
        {
            var bar = Stripe(parent, a, b, color, width);
            bar.useWorldSpace = false;
        }

        private static void Chevron(Transform parent, Vector3 center, Vector3 direction, Vector3 across, Color color)
        {
            var tip = center + direction * .23f;
            var tail = center - direction * .23f;
            Stripe(parent, tail - across * .45f, tip, color);
            Stripe(parent, tip, tail + across * .45f, color);
        }
    }
}
