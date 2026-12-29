using GenBall.BattleSystem.Framework;
using GenBall.Enemy.Visual;
using UnityEngine;

namespace GenBall.Enemy
{
    // Lives in the current scene, independently of the shooter once launched.
    public sealed class AcidPool : MonoBehaviour
    {
        public sealed class Contact { public float Until; }
        internal static readonly Color Tint = new(.59f, 1, .08f);
        private GameObject _source;
        private BattleEntity _target;
        private Vector3 _start, _end;
        private float _elapsed, _next;
        private LineRenderer _trail;
        private const float Flight = .45f;
        public bool Landed { get; private set; }

        internal static void Spit(GameObject source, BattleEntity target, Vector3 start, Vector3 end)
        {
            var pool = new GameObject("Acid").AddComponent<AcidPool>();
            pool._source = source;
            pool._target = target;
            pool._start = start;
            pool._end = end;
            pool._trail = CombatLine.Create(pool.transform, Tint, .28f);
            CombatLine.Segment(pool._trail, start, start);
        }

        private void FixedUpdate()
        {
            _elapsed += Time.fixedDeltaTime;
            if (!_target || _target.Get<DamageReceiverComponent>().IsDead || _elapsed > Flight + 4)
            {
                Destroy(gameObject);
                return;
            }
            if (_elapsed < Flight)
            {
                Vector3 Point(float t) => Vector3.Lerp(_start, _end, t) + Vector3.up * (4 * t * (1 - t));
                float t = _elapsed / Flight;
                CombatLine.Segment(_trail, Point(Mathf.Max(0, t - .14f)), Point(t));
                return;
            }
            if (!Landed)
            {
                Landed = true;
                _target.Get<IFieldReactions>()?.AcidLanded(_end, OrbisAttack.AcidRadius);
                _trail.enabled = false;
                var edge = CombatLine.Create(transform, Tint, .11f, true);
                CombatLine.Ring(edge, _end, OrbisAttack.AcidRadius, Vector3.up);
                var fill = CombatLine.Create(transform, new Color(.47f,1,.02f,.48f), OrbisAttack.AcidRadius, true);
                fill.alignment = LineAlignment.TransformZ;
                fill.transform.rotation = Quaternion.LookRotation(Vector3.up);
                CombatLine.Ring(fill, _end, OrbisAttack.AcidRadius * .5f, Vector3.up);
            }
            var position = _target.transform.position;
            if (position.y - _end.y <= 1.2f &&
                OrbisAttack.Inside(_end, position, OrbisAttack.AcidRadius))
            {
                if (!_target.TryGet<Contact>(out var contact))
                {
                    contact = new Contact();
                    _target.RegisterComponent(contact);
                }
                contact.Until = Time.time + .12f;
                if (_elapsed < _next) return;
                _next = _elapsed + .5f;
                OrbisAttack.Damage(_target, 6, _source ? _source : gameObject);
            }
        }
    }
}
