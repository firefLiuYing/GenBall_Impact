using System;
using System.Collections.Generic;
using GenBall.Enemy;
using UnityEngine;

namespace GenBall.Map
{
    [CreateAssetMenu(menuName = "GenBall/Relay Route")]
    public sealed class RelayRoute : ScriptableObject
    {
        [Serializable]
        public class Encounter
        {
            public string id;
            public int[] waves;
            [Tooltip("按波次逐只填写，留空则全为蓝球")]
            public OrbisKind[] roster;

            public string Validate(HashSet<string> ids)
            {
                if (string.IsNullOrWhiteSpace(id) || !ids.Add(id)) return "房间编号缺失或重复";
                if (waves == null || waves.Length == 0) return $"{id} 缺少波次";
                int slots = 0;
                foreach (int count in waves)
                {
                    if (count < 1 || count > 9) return $"{id} 每波需要 1 到 9 个出生位";
                    slots += count;
                }
                if (roster != null && roster.Length > 0 && (roster.Length != slots ||
                    Array.Exists(roster, kind => !Enum.IsDefined(typeof(OrbisKind), kind))))
                    return $"{id} 敌人种类或波次编组无效";
                return null;
            }

            public RelayRange.Room Place(RelayRange.Room template, Vector3 offset)
            {
                return new RelayRange.Room
                {
                    id = id, waves = waves, roster = roster,
                    zone = new Bounds(template.zone.center + offset, template.zone.size),
                    front = template.front + offset, rear = template.rear + offset
                };
            }
        }

        public string title;
        [Tooltip("修改房间顺序或存档语义时递增")]
        public int revision = 1;
        public Encounter[] approach;
        public Encounter finale;
        public string reveal;

        public static RelayRoute Sunrise => Resources.Load<RelayRoute>("Configs/SunriseRoute");

        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(reveal) || revision < 1)
                return "缺少路线标题、结尾或版本号";
            if (approach == null || approach.Length == 0 || finale == null)
                return "缺少站前遭遇或终战";
            var ids = new HashSet<string>();
            foreach (var encounter in approach)
            {
                if (encounter == null) return "站前遭遇为空";
                if (encounter.Validate(ids) is { } error) return error;
            }
            return finale.Validate(ids);
        }

        public int KillLimit(int completed)
        {
            int total = 0;
            for (int i = 0; i < completed; i++)
                foreach (int size in approach[i].waves) total += size;
            return total;
        }
    }
}
