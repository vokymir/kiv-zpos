using Core.Structures;
using System.Collections.Generic;
using System.Numerics;

namespace Core.PostProcessing
{
    public static class MeshOrientation
    {
        /// <summary>
        /// Propagates consistent triangle winding across a triangle index buffer,
        /// orienting each connected component to match the expected 2D winding in UV space.
        /// </summary>
        public static void UnifyOrientation(int[] indices, Vector3[] uvPoints, bool expectCcw = true)
        {
            int faceCount = indices.Length / 3;
            if (faceCount == 0)
                return;

            Dictionary<Edge, int> first = new Dictionary<Edge, int>();
            Dictionary<Edge, int> second = new Dictionary<Edge, int>();

            for (int i = 0; i < faceCount; i++)
            {
                int v1 = indices[i * 3];
                int v2 = indices[i * 3 + 1];
                int v3 = indices[i * 3 + 2];

                RegisterEdge(new Edge(v1, v2), i, first, second);
                RegisterEdge(new Edge(v2, v3), i, first, second);
                RegisterEdge(new Edge(v3, v1), i, first, second);
            }

            bool[] conquered = new bool[faceCount];
            List<int> tasks = new List<int>();

            for (int seed = 0; seed < faceCount; seed++)
            {
                if (conquered[seed])
                    continue;

                Vector3 p0 = uvPoints[indices[seed * 3]];
                Vector3 p1 = uvPoints[indices[seed * 3 + 1]];
                Vector3 p2 = uvPoints[indices[seed * 3 + 2]];

                double crossZ = (double)(p1.X - p0.X) * (p2.Y - p0.Y)
                              - (double)(p1.Y - p0.Y) * (p2.X - p0.X);
                bool isCcw = crossZ >= 0.0;

                if (isCcw != expectCcw)
                    (indices[seed * 3 + 1], indices[seed * 3 + 2]) = (indices[seed * 3 + 2], indices[seed * 3 + 1]);

                conquered[seed] = true;
                tasks.Add(seed);

                while (tasks.Count > 0)
                {
                    int ti = tasks[tasks.Count - 1];
                    tasks.RemoveAt(tasks.Count - 1);
                    ProcessTriangle(ti, first, second, conquered, tasks, indices);
                }
            }
        }

        private static void RegisterEdge(
            Edge e,
            int triangleIndex,
            Dictionary<Edge, int> first,
            Dictionary<Edge, int> second)
        {
            if (first.ContainsKey(e))
                second[e] = triangleIndex;
            else
                first[e] = triangleIndex;
        }

        private static void ProcessTriangle(
            int ti,
            Dictionary<Edge, int> first,
            Dictionary<Edge, int> second,
            bool[] conquered,
            List<int> tasks,
            int[] indices)
        {
            int v1 = indices[ti * 3];
            int v2 = indices[ti * 3 + 1];
            int v3 = indices[ti * 3 + 2];

            ProcessEdgeOrientation(ti, first, second, conquered, tasks, new Edge(v1, v2), indices);
            ProcessEdgeOrientation(ti, first, second, conquered, tasks, new Edge(v2, v3), indices);
            ProcessEdgeOrientation(ti, first, second, conquered, tasks, new Edge(v3, v1), indices);
        }

        private static void ProcessEdgeOrientation(
            int ti,
            Dictionary<Edge, int> first,
            Dictionary<Edge, int> second,
            bool[] conquered,
            List<int> tasks,
            Edge e,
            int[] indices)
        {
            if (first.TryGetValue(e, out int oi) && oi != ti)
            {
                if (!conquered[oi])
                {
                    (indices[oi * 3 + 1], indices[oi * 3 + 2]) = (indices[oi * 3 + 2], indices[oi * 3 + 1]);
                    tasks.Add(oi);
                    conquered[oi] = true;
                }
                return;
            }

            if (second.TryGetValue(e, out oi) && oi != ti)
            {
                if (!conquered[oi])
                {
                    (indices[oi * 3 + 1], indices[oi * 3 + 2]) = (indices[oi * 3 + 2], indices[oi * 3 + 1]);
                    tasks.Add(oi);
                    conquered[oi] = true;
                }
                return;
            }

            Edge reversed = new Edge(e.V2, e.V1);
            if (first.TryGetValue(reversed, out oi) && oi != ti)
            {
                if (!conquered[oi])
                {
                    tasks.Add(oi);
                    conquered[oi] = true;
                }
                return;
            }

            if (second.TryGetValue(reversed, out oi) && oi != ti)
            {
                if (!conquered[oi])
                {
                    tasks.Add(oi);
                    conquered[oi] = true;
                }
            }
        }
    }
}