using Core.DataStructures;
using Core.Delaunay;
using Core.IO;
using Core.Structures;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace Core.PostProcessing
{
    public static class IsotropicRemesher
    {
        public static (Vertex[] Vertices, int[] Indices) Remesh(
            Vertex[] vertices,
            int[] indices,
            int stepCount,
            string? distortionMapPath = "distortionMap.png")
        {
            // Parameterize the mesh onto the unit disc in the XY plane (CCW winding)
            (Vertex[] flatVertices, int[] flatIndices) = MeshParameterizer.Parameterize(
                vertices, indices, ParameterizationMode.MeanValue);

            CornerTable flatTable = new CornerTable(flatIndices, flatVertices.Length);
            BoundingBox flatBb = BoundingBox.FromVertices(flatVertices);

            double[] distortions = GetDistortions(flatVertices, vertices, indices);

            // Sample distortions onto a 2D pixel grid and optionally export as a grayscale PNG
            double[][] distortionMap = GetDistortionMap(flatVertices, flatIndices, flatTable, flatBb, distortions, 800);
            if (!string.IsNullOrEmpty(distortionMapPath))
                PngExporter.SaveGrayscale(distortionMap, distortionMapPath);

            // Initialize point distribution from the parameterized vertices
            Vector3[] pts = new Vector3[flatVertices.Length];
            for (int i = 0; i < flatVertices.Length; i++)
                pts[i] = flatVertices[i].Position;

            for (int i = 0; i < stepCount; i++)
            {
                Console.WriteLine($"Lloyd {i + 1}");
                pts = LloydStep(distortionMap, pts, flatBb);
            }

            // Build Delaunay triangulation in UV space
            int[] newIndices = DelaunayTriangulator.Build(pts);

            // Project the vertices back onto the 3D surface
            Vertex[] newVertices = BackProject(pts, vertices, flatVertices, flatIndices, flatTable);

            // Unify triangle orientations to match the original mesh winding
            MeshOrientation.UnifyOrientation(newIndices, pts);

            NormalsGenerator.Apply(newVertices, newIndices, NormalsMode.Smooth);
            return (newVertices, newIndices);
        }

        // Returns area distortion (original area / UV area) for each triangle
        private static double[] GetDistortions(Vertex[] flatVertices, Vertex[] origVertices, int[] indices)
        {
            int faceCount = indices.Length / 3;
            double[] result = new double[faceCount];

            for (int i = 0; i < faceCount; i++)
            {
                int i1 = indices[i * 3];
                int i2 = indices[i * 3 + 1];
                int i3 = indices[i * 3 + 2];

                double originalArea = Area(origVertices[i1].Position, origVertices[i2].Position, origVertices[i3].Position);
                double uvArea = Area(flatVertices[i1].Position, flatVertices[i2].Position, flatVertices[i3].Position);

                result[i] = uvArea > 1e-12 ? originalArea / uvArea : 0.0;
            }

            return result;
        }

        private static double Area(Vector3 p1, Vector3 p2, Vector3 p3)
        {
            double ax = p1.X - p2.X, ay = p1.Y - p2.Y, az = p1.Z - p2.Z;
            double bx = p3.X - p2.X, by = p3.Y - p2.Y, bz = p3.Z - p2.Z;

            double cx = ay * bz - az * by;
            double cy = az * bx - ax * bz;
            double cz = ax * by - ay * bx;

            return Math.Sqrt(cx * cx + cy * cy + cz * cz) * 0.5;
        }

        public static double[][] GetDistortionMap(
            Vertex[] flatVertices,
            int[] flatIndices,
            CornerTable flatTable,
            BoundingBox bb,
            double[] distortions,
            int resolution)
        {
            Console.WriteLine("Computing distortion map");
            double[][] result = new double[resolution][];

            for (int x = 0; x < resolution; x++)
            {
                result[x] = new double[resolution];
                int lastTriangle = 0;

                for (int y = 0; y < resolution; y++)
                {
                    float px = bb.MinX + (bb.SizeX * x) / resolution;
                    float py = bb.MinY + (bb.SizeY * y) / resolution;
                    Vector3 p = new Vector3(px, py, 0f);

                    int triangle = FindTriangle(p, lastTriangle, flatVertices, flatIndices, flatTable);

                    if (triangle >= 0)
                    {
                        result[x][y] = distortions[triangle];
                        lastTriangle = triangle;
                    }
                }
            }

            return result;
        }

        // Performs one Lloyd relaxation step on the UV points
        private static Vector3[] LloydStep(double[][] map, Vector3[] inputPoints, BoundingBox bb)
        {
            double sx = bb.SizeX / (double)map.Length;
            double sy = bb.SizeY / (double)map[0].Length;

            double[] sumX = new double[inputPoints.Length];
            double[] sumY = new double[inputPoints.Length];
            double[] ws = new double[inputPoints.Length];

            Vector3[] sorted = (Vector3[])inputPoints.Clone();
            Array.Sort(sorted, (a, b) => a.X.CompareTo(b.X));

            for (int x = 0; x < map.Length; x++)
            {
                for (int y = 0; y < map[x].Length; y++)
                {
                    double value = map[x][y];
                    if (value < 1e-7)
                        continue;

                    double px = bb.MinX + x * sx;
                    double py = bb.MinY + y * sy;

                    int index = FindClosest(sorted, px, py);

                    sumX[index] += value * px;
                    sumY[index] += value * py;
                    ws[index] += value;
                }
            }

            Vector3[] result = new Vector3[inputPoints.Length];
            for (int i = 0; i < inputPoints.Length; i++)
            {
                if (ws[i] > 0.0)
                    result[i] = new Vector3((float)(sumX[i] / ws[i]), (float)(sumY[i] / ws[i]), 0f);
                else
                    result[i] = sorted[i];
            }

            return result;
        }

        private static int FindClosest(Vector3[] sorted, double px, double py)
        {
            int initialGuess = BinarySearch(px, sorted);

            int index = initialGuess;
            double bestDist = SquareDistance2D(px, py, sorted[initialGuess]);

            int currentIndex = initialGuess - 1;
            while (currentIndex >= 0 && XDist(px, sorted[currentIndex].X) < bestDist)
            {
                double dist = SquareDistance2D(px, py, sorted[currentIndex]);
                if (dist < bestDist)
                {
                    index = currentIndex;
                    bestDist = dist;
                }
                currentIndex--;
            }

            currentIndex = initialGuess + 1;
            while (currentIndex < sorted.Length && XDist(sorted[currentIndex].X, px) < bestDist)
            {
                double dist = SquareDistance2D(px, py, sorted[currentIndex]);
                if (dist < bestDist)
                {
                    index = currentIndex;
                    bestDist = dist;
                }
                currentIndex++;
            }

            return index;
        }

        private static double SquareDistance2D(double px, double py, Vector3 q)
        {
            double dx = px - q.X;
            double dy = py - q.Y;
            return dx * dx + dy * dy;
        }

        private static double XDist(double ax, double bx)
        {
            double d = ax - bx;
            return d * d;
        }

        private static int BinarySearch(double value, Vector3[] a)
        {
            if (value < a[0].X)
                return 0;

            if (value > a[a.Length - 1].X)
                return a.Length - 1;

            int lo = 0;
            int hi = a.Length - 1;

            while (lo <= hi)
            {
                int mid = (hi + lo) / 2;

                if (value < a[mid].X)
                    hi = mid - 1;
                else if (value > a[mid].X)
                    lo = mid + 1;
                else
                    return mid;
            }

            return (a[lo].X - value) < (value - a[hi].X) ? lo : hi;
        }

        // Locates the UV triangle containing point p using the walking algorithm
        private static int FindTriangle(
            Vector3 p,
            int init,
            Vertex[] flatVertices,
            int[] flatIndices,
            CornerTable flatTable)
        {
            int current = init;
            HashSet<int> alreadyProcessed = new HashSet<int>();

            while (true)
            {
                alreadyProcessed.Add(current);

                Vector3 v1 = flatVertices[flatIndices[current * 3]].Position;
                Vector3 v2 = flatVertices[flatIndices[current * 3 + 1]].Position;
                Vector3 v3 = flatVertices[flatIndices[current * 3 + 2]].Position;

                bool rv1v2 = IsOnRightSide(p, v1, v2);
                bool rv2v3 = IsOnRightSide(p, v2, v3);
                bool rv3v1 = IsOnRightSide(p, v3, v1);

                if (!rv1v2 && !rv2v3 && !rv3v1)
                    return current;

                if (rv1v2)
                {
                    int next = Opposite(current, 2, flatTable);
                    if (next >= 0 && !alreadyProcessed.Contains(next))
                    {
                        current = next;
                        continue;
                    }
                }

                if (rv2v3)
                {
                    int next = Opposite(current, 0, flatTable);
                    if (next >= 0 && !alreadyProcessed.Contains(next))
                    {
                        current = next;
                        continue;
                    }
                }

                if (rv3v1)
                {
                    int next = Opposite(current, 1, flatTable);
                    if (next >= 0 && !alreadyProcessed.Contains(next))
                    {
                        current = next;
                        continue;
                    }
                }

                return -1;
            }
        }

        private static int Opposite(int triangle, int corner, CornerTable flatTable)
        {
            int opp = flatTable.opposite[triangle * 3 + corner];
            return opp < 0 ? -1 : opp / 3;
        }

        private static bool IsOnRightSide(Vector3 p, Vector3 v1, Vector3 v2)
        {
            return ((double)(v1.X - v2.X) * (p.Y - v2.Y) - (double)(v1.Y - v2.Y) * (p.X - v2.X)) > 0.0;
        }

        private static Vertex[] BackProject(
            Vector3[] points,
            Vertex[] origVertices,
            Vertex[] flatVertices,
            int[] flatIndices,
            CornerTable flatTable)
        {
            Vertex[] result = new Vertex[points.Length];
            int lastTriangle = 0;

            for (int i = 0; i < points.Length; i++)
            {
                int t = FindTriangle(points[i], lastTriangle, flatVertices, flatIndices, flatTable);
                Vector3 pos;

                if (t < 0)
                {
                    pos = Vector3.Zero;
                }
                else
                {
                    lastTriangle = t;
                    pos = BackProjectPoint(points[i], origVertices, t, flatVertices, flatIndices);
                }

                result[i] = Vertex.FromPositionNormal(pos.X, pos.Y, pos.Z);
            }

            return result;
        }

        private static Vector3 BackProjectPoint(
            Vector3 p,
            Vertex[] origVertices,
            int ti,
            Vertex[] flatVertices,
            int[] flatIndices)
        {
            int i1 = flatIndices[ti * 3];
            int i2 = flatIndices[ti * 3 + 1];
            int i3 = flatIndices[ti * 3 + 2];

            Vector3 p1 = flatVertices[i1].Position;
            Vector3 p2 = flatVertices[i2].Position;
            Vector3 p3 = flatVertices[i3].Position;

            double a = p1.X - p3.X;
            double b = p2.X - p3.X;
            double r1 = p.X - p3.X;
            double c = p1.Y - p3.Y;
            double d = p2.Y - p3.Y;
            double r2 = p.Y - p3.Y;

            double dd = a * d - b * c;
            if (Math.Abs(dd) <= 1e-12)
                return origVertices[i1].Position;

            double d1 = r1 * d - b * r2;
            double d2 = a * r2 - r1 * c;

            double w1 = d1 / dd;
            double w2 = d2 / dd;
            double w3 = 1.0 - w1 - w2;

            Vector3 o1 = origVertices[i1].Position;
            Vector3 o2 = origVertices[i2].Position;
            Vector3 o3 = origVertices[i3].Position;

            return new Vector3(
                (float)(o1.X * w1 + o2.X * w2 + o3.X * w3),
                (float)(o1.Y * w1 + o2.Y * w2 + o3.Y * w3),
                (float)(o1.Z * w1 + o2.Z * w2 + o3.Z * w3));
        }
    }
}