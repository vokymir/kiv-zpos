using Core.DataStructures;
using Core.Delaunay;
using Core.IO;
using Core.PostProcessing;
using Core.Structures;
using System;
using System.Collections.Generic;
using System.Numerics;
using Visualizer;

namespace IsotropicRemeshing
{
    public class Program
    {
        static void Main(string[] args)
        {
            IMeshImporter importer = MeshImporterFactory.Resolve("obj");
            string modelPath = args.Length > 0 ? args[0] : "Assets/Models/lion2.obj";
            MeshData data = importer.Load(modelPath);

            Vertex[] origVertices = LaplacianSmoother.CloneVertices(data.Vertices);
            int[] origIndices = data.Indices;
            NormalsGenerator.Apply(origVertices, origIndices, NormalsMode.Smooth);

            (Vertex[] remeshedVertices, int[] remeshedIndices) = Remesh(origVertices, origIndices, 500);

            VisualizerSession.Run(session =>
            {
                session.SetAnimation(
                    [origVertices, remeshedVertices],
                    [origIndices, remeshedIndices]
                );
            });
        }

        public static (Vertex[] Vertices, int[] Indices) Remesh(Vertex[] vertices, int[] indices, int stepCount)
        {
            // Parameterize the mesh onto the unit disc in the XY plane (CCW winding)
            (Vertex[] flatVertices, int[] flatIndices) = MeshParameterizer.Parameterize(
                vertices, indices, ParameterizationMode.MeanValue);

            CornerTable flatTable = new CornerTable(flatIndices, flatVertices.Length);
            BoundingBox flatBb = BoundingBox.FromVertices(flatVertices);

            double[] distortions = GetDistortions(flatVertices, vertices, indices);

            // The distortion map can be either uniform, or it can capture the distortion of the mapping.
            // Even better would be to take the curvature of the original surface into account.
            double[][] distortionMap = GetDistortionMap(flatVertices, flatIndices, flatTable, flatBb, distortions, 800);
            PngExporter.SaveGrayscale(distortionMap, "distortionMap.png");

            // Here, either use the original vertices (they are close to the desired distribution)
            // or generate random points distributed according to the distortion map.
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

        // Returns distortions for each triangle with respect to the UV mapping
        private static double[] GetDistortions(Vertex[] flatVertices, Vertex[] origVertices, int[] indices)
        {
            // TODO: Add implementation of area distortion calculation (originalArea / uvArea)
            double[] res = new double[indices.Length / 3];
            for (int i = 0; i < indices.Length; i += 3)
            {
                int[] inds = [indices[i], indices[i + 1], indices[i + 2]];
                var origArea = Area(origVertices[inds[0]].Position, origVertices[inds[1]].Position, origVertices[inds[2]].Position);
                var uvArea = Area(flatVertices[inds[0]].Position, flatVertices[inds[1]].Position, flatVertices[inds[2]].Position);
                res[i / 3] = origArea / uvArea;
            }
            return res;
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
                    // Find X and Y coordinates of the pixel
                    float px = bb.MinX + (bb.SizeX * x) / resolution;
                    float py = bb.MinY + (bb.SizeY * y) / resolution;
                    Vector3 p = new Vector3(px, py, 0f);

                    // Find the triangle containing p
                    int triangle = FindTriangle(p, lastTriangle, flatVertices, flatIndices, flatTable);

                    // Pixel may lie outside the mesh, in which case FindTriangle returns a negative index
                    if (triangle >= 0)
                    {
                        result[x][y] = distortions[triangle];
                        lastTriangle = triangle;
                    }
                }
            }

            return result;
        }

        // Performs one Lloyd step on the UV points
        private static Vector3[] LloydStep(double[][] map, Vector3[] inputPoints, BoundingBox bb)
        {
            // TODO: Add Lloyd step implementation
            var n = inputPoints.Length;
            var out_pts = new Vector3[n];

            // locationg nearest vtx using sort in X
            int[] sorted_inds = new int[n];
            for (int i = 0; i < n; ++i) { sorted_inds[i] = i; }
            Array.Sort(sorted_inds, (a, b) => inputPoints[a].X.CompareTo(inputPoints[b].X));

            var ws = new Vector3[n];
            var weight_sum = new double[n];

            int h = map.Length;
            int w = map[0].Length;

            int minX = Math.Max(0, (int)Math.Floor(bb.MinX));
            int maxX = Math.Min(w - 1, (int)Math.Ceiling(bb.MaxX));
            int minY = Math.Max(0, (int)Math.Floor(bb.MinY));
            int maxY = Math.Min(h - 1, (int)Math.Ceiling(bb.MaxY));

            for (int py = minY; py < maxY; ++py)
            {
                for (int px = minX; px < maxX; ++px)
                {
                    double wei = map[py][px];
                    if (wei <= 0) { continue; }

                    int nearest_nei = Find_Nearest_Nei(px, py, inputPoints, sorted_inds);

                    ws[nearest_nei] += new Vector3(px, py, 0) * (float)wei;
                    weight_sum[nearest_nei] += wei;
                } 
            }

            for (int i = 0; i < n; ++i)
            {
                if (weight_sum[i] > 0)
                { out_pts[i] = ws[i] / (float)weight_sum[i]; }
                else
                { out_pts[i] = inputPoints[i]; }
            }

            return out_pts;
        }

        private static int Find_Nearest_Nei(int px, int py, Vector3[] pts, int[] sorted_inds)
        {
            int low = 0;
            int high = pts.Length - 1;
            while (low < high)
            {
                int mid = low + (high - low) / 2;
                if (pts[sorted_inds[mid]].X < px)
                { low = mid + 1; }
                else { high = mid; }
            }
            // pos - index (position) in sorted_inds
            // idx - index in pts (translated via sorted_inds)
            int nearest_in_X_pos = low;
            int nearest_in_X_idx = sorted_inds[nearest_in_X_pos];

            int best_pos = nearest_in_X_pos;
            int best_idx = nearest_in_X_idx;

            float dx0 = px - pts[best_idx].X;
            float dy0 = py - pts[best_idx].Y;
            float best_dist_sq = dx0 * dx0 + dy0 * dy0;

            // search LEFT
            for (int i = best_pos - 1; i >= 0; --i)
            {
                int idx = sorted_inds[i];
                float dx = px - pts[idx].X;
                if (dx * dx >= best_dist_sq) { break; }

                float dy = py - pts[idx].Y;
                float dist_sq = dx * dx + dy * dy;
                if (dist_sq < best_dist_sq)
                {
                    best_dist_sq = dist_sq;
                    best_idx = idx;
                }
            }

            // search RIGHT
            for (int i = best_pos + 1; i < sorted_inds.Length; ++i)
            {
                int idx = sorted_inds[i];
                float dx = px - pts[idx].X;
                if (dx * dx >= best_dist_sq) { break; }

                float dy = py - pts[idx].Y;
                float dist_sq = dx * dx + dy * dy;
                if (dist_sq < best_dist_sq)
                {
                    best_dist_sq = dist_sq;
                    best_idx = idx;
                }
            }

            return best_idx;
        }

        // Locates the UV triangle containing point p starting from triangle index init
        private static int FindTriangle(
            Vector3 p,
            int init,
            Vertex[] flatVertices,
            int[] flatIndices,
            CornerTable flatTable)
        {
            // TODO: Add triangle location using the walking algorithm.
            // Note: UV triangles are CCW, so p lies outside edge (v1, v2) when ((v1 - v2) x (p - v2)).Z > 0.
            // Corner offsets in flatTable.opposite for triangle t:
            //   3 * t + 0 -> opposite edge (v2, v3)
            //   3 * t + 1 -> opposite edge (v3, v1)
            //   3 * t + 2 -> opposite edge (v1, v2)
            // Remember to check for -1 (border) before dividing an opposite corner index by 3.
            var curr = init;
            while (true)
            {
                var A = flatVertices[flatIndices[3 * curr + 0]].Position;
                var B = flatVertices[flatIndices[3 * curr + 1]].Position;
                var C = flatVertices[flatIndices[3 * curr + 2]].Position;
                var pts = new Vector3[] {A, B, C};

                var outsider = false;
                for (int i = 0; i < pts.Length; ++i)
                {
                    var v1 = pts[i];
                    var v2 = pts[(i+1)%pts.Length];
                    bool lies_outside = Vector3.Cross(v1 - v2, p - v2).Z > 0;
     
                    if (lies_outside)
                    {
                        outsider = true;
                        var plus = i == 0 ? 2 : i == 1 ? 0 : 1;
                        var op = flatTable.opposite[3 * curr + plus];
                        if (op < 0) { return -1; }
                        curr = op / 3;
                        break;
                    }
                }
                if (!outsider) { return curr; }
            }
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