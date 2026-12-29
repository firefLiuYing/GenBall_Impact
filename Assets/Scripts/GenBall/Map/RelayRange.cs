using System;
using System.Collections.Generic;
using GenBall.Event.Params;
using GenBall.Enemy;
using UnityEngine;

namespace GenBall.Map
{
    // Static scene data. Spawn anchors are baked by the existing map editor.
    public sealed class RelayRange : MonoBehaviour
    {
        public const string SceneName = "RelayRange";
        public const int Entrance = 0;
        public const int Station = 1;

        [Serializable]
        public class Room : RelayRoute.Encounter
        {
            public Bounds zone;

            public OrbisKind Kind(int wave, int slot)
            {
                if (roster == null || roster.Length == 0) return OrbisKind.Blue;
                for (int i = 0; i < wave; i++) slot += waves[i];
                return roster[slot];
            }
            public Vector3 front;
            public Vector3 rear;

            public Vector3 Slot(int index, Vector3 player)
            {
                var center = Mathf.Abs(player.z - front.z) >= Mathf.Abs(player.z - rear.z) ? front : rear;
                float x = ((index + 1) / 2) * (index % 2 == 0 ? 1.7f : -1.7f);
                return center + Vector3.right * x;
            }
        }

        public GameObject gate;
        public Room a;
        public Room b;
        public Bounds station;
        public string enemyType = "NormalOrbis";

        [Header("B 区断电线路")]
        public Bounds track;
        public float ringZ, shutterZ;
        public Vector3 lever;
        public Renderer[] endSignals;
        public Material casing;
        public Vector3 Ring => new(track.center.x, 1.55f, ringZ);
        public Bounds Shutter => new(new Vector3(lever.x, 2, shutterZ), new Vector3(3, 4, .4f));

        [Header("站前白盒模板")]
        public Transform entranceWall;
        public Transform threshold;
        public Transform[] stretches;
        public Room[] Approach { get; private set; }
        public GameObject[] Gates { get; private set; }
        public Vector3 EntranceOffset { get; private set; }

        // Keep the baked station and circuit fixed. Extend only the entrance end.
        public string Configure(RelayRoute route)
        {
            if (!route)
            {
                Approach = new[] { a };
                Gates = new[] { gate };
                return ValidateLayout();
            }
            if (route.Validate() is { } invalid) return invalid;
            if (!entranceWall || !threshold || stretches == null || stretches.Length != 3 ||
                Array.Exists(stretches, part => !part) || !gate || a == null || b == null)
                return "站前白盒模板缺失";
            int count = route.approach.Length;
            var step = Vector3.forward * (gate.transform.position.z - entranceWall.position.z - entranceWall.localScale.z / 2);
            if (step.z <= a.zone.size.z) return "站前房间间距不足";
            Approach = new Room[count];
            Gates = new GameObject[count];
            b = route.finale.Place(b, Vector3.zero);
            for (int i = 0; i < count; i++)
                Approach[i] = route.approach[i].Place(a, (i + 1 - count) * step);
            if (ValidateLayout() is { } error) return error;

            EntranceOffset = (1 - count) * step;
            entranceWall.position += EntranceOffset;
            foreach (var part in stretches)
            {
                part.position += EntranceOffset / 2;
                part.localScale -= EntranceOffset;
            }
            Gates[count - 1] = gate;
            for (int i = 0; i < count - 1; i++)
            {
                var offset = (i + 1 - count) * step;
                Instantiate(threshold, transform).position = threshold.position + offset;
                var door = Instantiate(gate, transform);
                door.name = Approach[i].id + " Gate";
                door.transform.position = gate.transform.position + offset;
                door.transform.localScale = new Vector3(entranceWall.localScale.x, 6, gate.transform.localScale.z);
                Gates[i] = door;
            }
            return null;
        }

        public string ValidateLayout()
        {
            if (!gate || a == null || b == null || station.size.sqrMagnitude == 0)
                return "缺少房间、门或检修站";
            var ids = new HashSet<string>();
            var rooms = new List<Room>(Approach ?? new[] { a }) { b };
            foreach (var room in rooms)
            {
                if (room.Validate(ids) is { } error) return error;
                foreach (int size in room.waves)
                {
                    for (int i = 0; i < size; i++)
                        if (!room.zone.Contains(room.Slot(i, room.front)) ||
                            !room.zone.Contains(room.Slot(i, room.rear))) return "出生位超出房间";
                }
            }
            if (!casing || (endSignals != null && Array.Exists(endSignals, item => !item)) ||
                !b.zone.Contains(track.min) || !b.zone.Contains(track.max) ||
                !track.Contains(Ring) || track.extents.x < RelayCircuit.Radius || track.size.z < 1 ||
                !b.zone.Contains(lever) || lever.y < 1 || lever.y > 2 ||
                !(shutterZ > track.max.z && lever.z - shutterZ >= 4) ||
                lever.x - b.zone.min.x < 8 || b.zone.max.x - lever.x < 8)
                return "B 区导轨、放电环、捷径或断电拉杆配置无效";
            return SpawnEnemyParams.Validate(enemyType, 0, 60, 0);
        }
    }
}
