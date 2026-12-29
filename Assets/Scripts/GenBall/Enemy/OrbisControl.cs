using GenBall.BattleSystem.Command;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Mover;
using UnityEngine;

namespace GenBall.Enemy
{
    public enum OrbisKind { Blue = 0, Bomber = 1, Acid = 2, Devourer = 3 }
    public enum OrbState { Free, Tethered, Channel, Stored, Flying }

    // A single owner may drive a ball. Containment preempts motion, which preempts attacks.
    public sealed class OrbisControl
    {
        private readonly BattleEntity _entity;
        public OrbisKind Kind { get; }
        public int Weight { get; }
        public OrbState State { get; private set; }
        public bool Controlled => State != OrbState.Free;
        public bool Contained => State == OrbState.Stored || State == OrbState.Flying;

        public OrbisControl(BattleEntity entity, OrbisKind kind, int weight)
        {
            _entity = entity;
            Kind = kind;
            Weight = kind == OrbisKind.Devourer ? Mathf.Max(2, weight) : weight;
        }

        public bool Take(OrbState next)
        {
            if (next == OrbState.Flying)
            {
                if (State != OrbState.Stored) return false;
            }
            else
            {
                if (next == OrbState.Free || Contained || (Controlled && next != OrbState.Stored)) return false;
                _entity.Get<IAttack>()?.Cancel();
                var dispatcher = _entity.Get<CommandDispatcherComponent>();
                dispatcher?.ClearBuffer();
                dispatcher?.Issue(new MoveCommand(Vector3.zero));
                _entity.GetComponent<RigidbodyMover>()?.SetVelocity(Vector3.zero);
            }
            State = next;
            return true;
        }

        public void Release(OrbState owner)
        {
            if (owner != State) return;
            State = OrbState.Free;
            if (_entity) _entity.GetComponent<RigidbodyMover>()?.SetVelocity(Vector3.zero);
        }

        public void Paint(Transform model)
        {
            if (Kind == OrbisKind.Blue || !model || !model.TryGetComponent<Renderer>(out var shell)) return;
            var block = new MaterialPropertyBlock();
            shell.GetPropertyBlock(block);
            Color color = Kind == OrbisKind.Bomber ? new Color(1, .48f, .015f) :
                Kind == OrbisKind.Acid ? new Color(.4f, .95f, .05f) : new Color(.67f, .18f, 1);
            block.SetColor("_Armor", color);
            block.SetColor("_Core", Color.Lerp(color, Color.white, .52f));
            block.SetColor("_Warning", Kind == OrbisKind.Bomber ? Color.red : Color.magenta);
            shell.SetPropertyBlock(block);
        }
    }
}
