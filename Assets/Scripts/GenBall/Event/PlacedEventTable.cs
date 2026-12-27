using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GenBall.Event
{
    /// <summary>
    /// ScriptableObject holding designer-defined placed events from CSV import.
    /// Placed event IDs start at 6000 to avoid conflicts with the GlobalEventId enum.
    /// Asset path: Assets/Resources/Configs/PlacedEventTable.asset
    /// </summary>
    public class PlacedEventTable : ScriptableObject
    {
        public List<PlacedEventEntry> entries = new();

        /// <summary>
        /// Validate that no placed event IDs conflict with GlobalEventId enum values
        /// or duplicate each other. Returns null if valid, error message otherwise.
        /// </summary>
        public string ValidateNoConflicts() => ValidateIds(entries);

        public static string ValidateIds(IEnumerable<PlacedEventEntry> events)
        {
            var enumValues = new HashSet<int>(
                System.Enum.GetValues(typeof(GlobalEventId)).Cast<int>());

            var seenIds = new HashSet<int>();
            foreach (var e in events)
            {
                if (e == null || e.id <= 0)
                    return "事件表有空行或无效编号。请检查 PlacedEvents.csv 并重新导入。";
                if (enumValues.Contains(e.id))
                    return $"[{e.id}] {e.name} 与全局事件编号冲突。请改用空闲编号并重新导入 PlacedEvents.csv。";
                if (!seenIds.Add(e.id))
                    return $"事件编号 {e.id} 重复。请在 PlacedEvents.csv 中分配唯一编号后重新导入。";
            }
            return null;
        }
    }

    [System.Serializable]
    public class PlacedEventEntry
    {
        public int id;
        public string name;
        public string displayName;
        /// <summary>
        /// Assembly-qualified name of the default parameter type, or empty.
        /// Example: "GenBall.Event.Params.SpawnEnemyParams, Assembly-CSharp"
        /// </summary>
        public string defaultParamType;
    }
}
