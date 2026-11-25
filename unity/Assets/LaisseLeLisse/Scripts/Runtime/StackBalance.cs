using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Which stones of a pile must fall (plan 22). Plain data, so the rule is testable without Unity objects.
    /// A stone falls, with all it carries, when its support is not in the list, or when the mass-weighted centre of all it carries
    /// leaves the ellipse BalanceFraction * size / 2 of the stone that carries it.
    /// </summary>
    public static class StackBalance
    {
        public const float BalanceFraction = 0.6f;

        public readonly struct Stone
        {
            public readonly int Id, SupportId;
            public readonly Vector3 Centre, Size;
            public readonly Quaternion Rotation;
            public readonly float Mass;
            /// <summary>It lies against its support after a fall: still carried, never weighed.</summary>
            public readonly bool Leaning;

            public Stone(int id, int supportId, Vector3 centre, Vector3 size, Quaternion rotation, float mass, bool leaning)
            {
                Id = id; SupportId = supportId; Centre = centre; Size = size; Rotation = rotation; Mass = mass; Leaning = leaning;
            }
        }

        /// <summary>The ids that must fall, in the order of the list. A Leaning stone and what only it carries are left out of every weighted centre, and the centre test does not make a Leaning stone fall by itself; they fall with a support that falls.</summary>
        public static List<int> Falls(IReadOnlyList<Stone> stones)
        {
            var result = new List<int>();
            if (stones == null || stones.Count == 0) return result;

            var index = new Dictionary<int, int>();
            for (int i = 0; i < stones.Count; i++) index[stones[i].Id] = i;
            var children = new Dictionary<int, List<int>>();
            for (int i = 0; i < stones.Count; i++)
            {
                var s = stones[i];
                if (s.SupportId == 0 || !index.ContainsKey(s.SupportId)) continue;
                if (!children.TryGetValue(s.SupportId, out var list)) children[s.SupportId] = list = new List<int>();
                list.Add(i);
            }

            var falls = new HashSet<int>();
            void Mark(int i)
            {
                if (!falls.Add(i)) return;
                if (children.TryGetValue(stones[i].Id, out var kids)) foreach (var k in kids) Mark(k);
            }

            // a support that is not there
            for (int i = 0; i < stones.Count; i++)
            {
                var s = stones[i];
                if (s.SupportId != 0 && !index.ContainsKey(s.SupportId)) Mark(i);
            }

            // the balance of every stone that carries something
            var visited = new HashSet<int>();
            for (int i = 0; i < stones.Count; i++)
            {
                if (falls.Contains(i) || !children.ContainsKey(stones[i].Id)) continue;
                visited.Clear();
                visited.Add(i);
                double mass = 0, mx = 0, mz = 0;
                Weigh(i);
                void Weigh(int at)
                {
                    foreach (var k in children[stones[at].Id])
                    {
                        var kid = stones[k];
                        if (kid.Leaning || !visited.Add(k)) continue;
                        mass += kid.Mass; mx += kid.Mass * kid.Centre.x; mz += kid.Mass * kid.Centre.z;
                        if (children.ContainsKey(kid.Id)) Weigh(k);
                    }
                }
                if (mass <= 0) continue;
                var s = stones[i];
                var off = new Vector3((float)(mx / mass) - s.Centre.x, 0f, (float)(mz / mass) - s.Centre.z);
                var local = Quaternion.Inverse(StackSeat.Flat(s.Rotation)) * off;
                var hx = BalanceFraction * s.Size.x * 0.5f;
                var hz = BalanceFraction * s.Size.z * 0.5f;
                var inside = hx > 0f && hz > 0f && (local.x * local.x) / (hx * hx) + (local.z * local.z) / (hz * hz) <= 1f;
                if (!inside) foreach (var k in children[s.Id]) if (!stones[k].Leaning) Mark(k);
            }

            for (int i = 0; i < stones.Count; i++) if (falls.Contains(i)) result.Add(stones[i].Id);
            return result;
        }
    }
}
