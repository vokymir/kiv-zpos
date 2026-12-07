using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using Framework;
using Delaunay;

namespace Framework
{
    class Remeshing
    {
        public static TriangleMesh remesh(TriangleMesh mesh, int stepCount)
        {
            TriangleMesh flat = mesh.getFlat();
            flat.InitializeDataStructure();

            double[] distortions = getDistortions(flat, mesh);

            // the distortion map can be either uniform, or it can capture the distortion of the mapping
            // even better would be to take the curvature of the original surface into account
            double[][] distortionMap = getDistortionMap(flat, distortions, 800);

            exportDistortionMap(distortionMap, "distortionMap.png");

            // here, either use the original ones (they are close to the desired distribution)
            // even better would be to generate random points with distrinution according to the distortion map            
            Point3D[] pts = flat.Points;

            for (int i = 0; i < stepCount; i++)
            {
                Console.WriteLine("Lloyd " + (i+1).ToString());
                // perform the lloyd step
                pts = LloydStep(distortionMap, pts, flat.BoundingBox);
            }


            TriangleMesh result = new TriangleMesh();

            // build Delaunay triangulation
            result.Triangles = Delaunay.Delaunay.Build(pts);

            // project the mapping back to 3D
            result.Points = backProject(pts, mesh, flat);

            // unify triangle orientations
            unifyOrientation(result);

            return result;
        }

        // returns distortions for each triangle with respect to a UV mapping
        private static double[] getDistortions(TriangleMesh flat, TriangleMesh mesh)
        {
            //TODO: Add implementation of area distortion calculation
            // return null;

            #region Hidden
            double[] result = new double[mesh.Triangles.Length];
            for (int i = 0; i < mesh.Triangles.Length; i++)
            {
                Triangle t = mesh.Triangles[i];
                double originalArea = area(mesh.Points[t.V1], mesh.Points[t.V2], mesh.Points[t.V3]);
                double UVarea = area(flat.Points[t.V1], flat.Points[t.V2], flat.Points[t.V3]);

                // the distortion is just the ratio between original and flattened area
                result[i] = originalArea / UVarea;
            }
            return (result);
            #endregion
        }

        static double area(Point3D p1, Point3D p2, Point3D p3)
        {
            Point3D v1 = p1 - p2;
            Point3D v2 = p3 - p2;
            return ((v1.CrossProduct(v2)).Abs() / 2);

        }

        private static void exportDistortionMap(double[][] distortionMap, string p)
        {
            Bitmap bmp = new Bitmap(distortionMap[0].Length, distortionMap[0].Length);
            double max = 0;
            for (int x = 0; x < distortionMap.Length; x++)
            {
                for (int y = 0; y < distortionMap.Length; y++)
                {
                    max = Math.Max(max, distortionMap[x][y]);
                }
            }

            for (int x = 0; x < distortionMap.Length; x++)
            {
                for (int y = 0; y < distortionMap.Length; y++)
                {
                    int v = (int)(255 * distortionMap[x][y] / max);
                    bmp.SetPixel(x, y, Color.FromArgb(v, v, v));
                }
            }
            bmp.Save(p);
        }

        public static double[][] getDistortionMap(TriangleMesh flat, double[] distortions, int resolution)
        {
            Console.WriteLine("Computing distortion map");
            BoundingBox bb = flat.BoundingBox;
            double[][] result = new double[resolution][];
            for (int x = 0; x < resolution; x++)
            {
                result[x] = new double[resolution];
                int lastTriangle = 0;
                for (int y = 0; y < resolution; y++)
                {
                    // first, find X and Y coordinates of the pixel
                    Point3D p = new Point3D();
                    p.X = bb.MinPoint.X + ((bb.MaxPoint.X - bb.MinPoint.X) * x) / resolution;
                    p.Y = bb.MinPoint.Y + ((bb.MaxPoint.Y - bb.MinPoint.Y) * y) / resolution;

                    // now, find the triangle
                    int triangle = findTriangle(p, lastTriangle, flat);

                    // maybe the pixel does not lie any any triangle, in that case we would get a negative result
                    if (triangle >= 0)
                    {
                        result[x][y] = distortions[triangle];
                        lastTriangle = triangle;
                    }
                }
            }
            return (result);
        }        

        // performs one lloyd step on vertices of the mesh
        static Point3D[] LloydStep(double[][] map, Point3D[] InputPoints, BoundingBox bb)
        {
            // TODO: add Lloyd step implementation
            // return null;

            #region Hidden
            double sx = (bb.MaxPoint.X - bb.MinPoint.X) / map.Length;
            double sy = (bb.MaxPoint.Y - bb.MinPoint.Y) / map[0].Length;

            Point3D[] result = new Point3D[InputPoints.Length];
            double[] ws = new double[InputPoints.Length];
            Point3D[] sorted = (Point3D[])InputPoints.Clone();

            Array.Sort(sorted, new Point3DComparer());

            int resolution = map.Length;

            for (int x = 0; x < map.Length; x++)
            {
                for (int y = 0; y < map[x].Length; y++)
                {
                    double value = map[x][y];

                    if (value < 1E-7)
                    {
                        continue;
                    }

                    Point3D p = new Point3D(bb.MinPoint.X + x * sx, bb.MinPoint.Y + y * sy, 0);

                    int index = FindClosest(sorted, p);

                    result[index] += value * p;
                    ws[index] += value;
                }
            }

            for (int i = 0; i < InputPoints.Length; i++)
            {
                if (ws[i] > 0)
                {
                    result[i] *= 1 / ws[i];
                }
                else
                {
                    result[i] = sorted[i];
                }

            }

            return result;
            #endregion
        }

        static int FindClosest(Point3D[] sorted, Point3D p)
        {
            int initialGuess = BinarySearch(p.X, sorted);


            int index = initialGuess;
            double bestDist = p.SquareDistanceTo(sorted[initialGuess]);

            //left
            int currentIndex = initialGuess - 1;
            while (currentIndex >= 0 && XDist(p, sorted[currentIndex]) < bestDist)
            {
                double dist = p.SquareDistanceTo(sorted[currentIndex]);
                if (dist < bestDist)
                {
                    index = currentIndex;
                    bestDist = dist;
                }

                currentIndex--;
            }

            //right
            currentIndex = initialGuess + 1;
            while (currentIndex < sorted.Length && XDist(sorted[currentIndex], p) < bestDist)
            {
                double dist = p.SquareDistanceTo(sorted[currentIndex]);
                if (dist < bestDist)
                {
                    index = currentIndex;
                    bestDist = dist;
                }

                currentIndex++;
            }

            return index;
        }

        static double XDist(Point3D a, Point3D b)
        {
            double value = a.X - b.X;
            return value * value;
        }

        static int BinarySearch(double value, Point3D[] a)
        {
            if (value < a[0].X)
            {
                return 0;
            }

            if (value > a[a.Length - 1].X)
            {
                return a.Length - 1;
            }

            int lo = 0;
            int hi = a.Length - 1;

            while (lo <= hi)
            {
                int mid = (hi + lo) / 2;

                if (value < a[mid].X)
                {
                    hi = mid - 1;
                }
                else if (value > a[mid].X)
                {
                    lo = mid + 1;
                }
                else
                {
                    return mid;
                }
            }
            // lo == hi + 1
            return (a[lo].X - value) < (value - a[hi].X) ? lo : hi;
        }

        static int findTriangle(Point3D p, int init, TriangleMesh flat)
        {
            // TODO: add location of the nearest triangle
            // return -1;
            int current = init;
            HashSet<int> alreadyProcessed = new HashSet<int>();

            while (true)
            {
                alreadyProcessed.Add(current);
                Triangle t = flat.Triangles[current];

                Point3D v1 = flat.Points[t.V1];
                Point3D v2 = flat.Points[t.V2];
                Point3D v3 = flat.Points[t.V3];

                bool rv1v2 = IsOnRightSide(p, v1, v2);
                bool rv2v3 = IsOnRightSide(p, v2, v3);
                bool rv3v1 = IsOnRightSide(p, v3, v1);

                int next = 0;

                if (!rv1v2 && !rv2v3 && !rv3v1)
                {
                    return current;
                }

                if (rv1v2 && !alreadyProcessed.Contains(next = Opposite(current, 2, flat)))
                {
                    current = next;
                    continue;
                }

                if (rv2v3 && !alreadyProcessed.Contains(next = Opposite(current, 0, flat)))
                {
                    current = next;
                    continue;
                }

                if (rv3v1 && !alreadyProcessed.Contains(next = Opposite(current, 1, flat)))
                {
                    current = next;
                    continue;
                }

                return -1;
            }
        }

        static int Opposite(int triangle, int corner, TriangleMesh flat)
        {
            return flat.opposite[triangle * 3 + corner] / 3;
        }

        static bool IsOnRightSide(Point3D p, Point3D v1, Point3D v2)
        {
            return ((v1 - v2).CrossProduct(p - v2)).Z < 0;
        }

        static Point3D[] backProject(Point3D[] points, TriangleMesh mesh, TriangleMesh UV)
        {
            Point3D[] result = new Point3D[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                int t = findTriangle(points[i], 0, UV);
                if (t < 0)
                    result[i] = new Point3D(0, 0, 0);
                else
                    result[i] = backProjectPoint(points[i], mesh, t, UV);
            }

            return (result);
        }

        static Point3D backProjectPoint(Point3D p, TriangleMesh mesh, int ti, TriangleMesh UV)
        {
            Triangle t = UV.Triangles[ti];
            Point3D p1 = UV.Points[t.V1];
            Point3D p2 = UV.Points[t.V2];
            Point3D p3 = UV.Points[t.V3];

            double a = p1.X - p3.X;
            double b = p2.X - p3.X;
            double r1 = p.X - p3.X;
            double c = p1.Y - p3.Y;
            double d = p2.Y - p3.Y;
            double r2 = p.Y - p3.Y;

            double dd = a * d - b * c;
            double d1 = r1 * d - b * r2;
            double d2 = a * r2 - r1 * c;

            double w1 = d1 / dd;
            double w2 = d2 / dd;
            double w3 = 1 - w1 - w2;

            Point3D result = mesh.Points[t.V1] * w1 + mesh.Points[t.V2] * w2 + mesh.Points[t.V3] * w3;

            return (result);
        }

        static void unifyOrientation(TriangleMesh mesh)
        {
            Dictionary<Edge, int> first = new Dictionary<Edge, int>();
            Dictionary<Edge, int> second = new Dictionary<Edge, int>();

            for (int i = 0; i < mesh.Triangles.Length; i++)
            {
                Triangle t = mesh.Triangles[i];
                Edge e = new Edge(t.V1, t.V2);
                if (first.ContainsKey(e))
                    second.Add(e, i);
                else first.Add(e, i);
                e = new Edge(t.V2, t.V3);
                if (first.ContainsKey(e))
                    second.Add(e, i);
                else first.Add(e, i);
                e = new Edge(t.V3, t.V1);
                if (first.ContainsKey(e))
                    second.Add(e, i);
                else first.Add(e, i);
            }

            int tmp = mesh.Triangles[0].V2;
            mesh.Triangles[0].V2 = mesh.Triangles[0].V3;
            mesh.Triangles[0].V3 = tmp;

            bool[] conquered = new bool[mesh.Triangles.Length];
            conquered[0] = true;
            List<int> tasks = new List<int>();
            tasks.Add(0);
            while (tasks.Count > 0)
            {
                int ti = tasks[tasks.Count - 1];
                tasks.RemoveAt(tasks.Count - 1);
                processTriangle(ti, first, second, conquered, tasks, mesh);
            }
        }

        static void processTriangle(int ti, Dictionary<Edge, int> first, Dictionary<Edge, int> second, bool[] conquered, List<int> tasks, TriangleMesh mesh)
        {
            Triangle t = mesh.Triangles[ti];

            Edge e = new Edge(t.V1, t.V2);
            processEdgeOrientation(ti, first, second, conquered, tasks, e, mesh);
            e = new Edge(t.V2, t.V3);
            processEdgeOrientation(ti, first, second, conquered, tasks, e, mesh);
            e = new Edge(t.V3, t.V1);
            processEdgeOrientation(ti, first, second, conquered, tasks, e, mesh);
        }

        static void processEdgeOrientation(int ti, Dictionary<Edge, int> first, Dictionary<Edge, int> second, bool[] conquered, List<int> tasks, Edge e, TriangleMesh mesh)
        {
            if (first.ContainsKey(e) && (first[e] != ti))
            {
                int oi = first[e];
                if (!conquered[oi])
                {
                    Triangle op = mesh.Triangles[oi];
                    int tmp = op.V3;
                    op.V3 = op.V2;
                    op.V2 = tmp;
                    mesh.Triangles[oi] = op;
                    tasks.Add(oi);
                    conquered[oi] = true;
                }
                return;
            }
            if (second.ContainsKey(e) && (second[e] != ti))
            {
                int oi = second[e];
                if (!conquered[oi])
                {
                    Triangle op = mesh.Triangles[oi];
                    int tmp = op.V3;
                    op.V3 = op.V2;
                    op.V2 = tmp;
                    mesh.Triangles[oi] = op;
                    tasks.Add(oi);
                    conquered[oi] = true;
                }
                return;
            }
            Edge e2 = new Edge(e.v2, e.v1);
            if (first.ContainsKey(e2) && (first[e2] != ti))
            {
                int oi = first[e2];
                Triangle op = mesh.Triangles[oi];
                if (!conquered[oi])
                {
                    tasks.Add(oi);
                    conquered[oi] = true;
                }
                return;
            }
            if (second.ContainsKey(e2) && (second[e2] != ti))
            {
                int oi = second[e2];
                Triangle op = mesh.Triangles[oi];
                if (!conquered[oi])
                {
                    tasks.Add(oi);
                    conquered[oi] = true;
                }
                return;
            }
        }
    }

    // edge data structure
    struct Edge
    {
        // start and end vertex
        public int v1, v2;

        // hash code - needed for the dictionary
        public override int GetHashCode()
        {
            return (v1 + 10000 * v2);
        }

        //constructor - simplicity incarnate.
        public Edge(int v1, int v2)
        {
            this.v1 = v1;
            this.v2 = v2;
        }

        // equality operator. Edges are equal, when start and end point coiincide. 
        // Edge cannot be equal to anyhing than an edge
        public override bool Equals(object obj)
        {
            if (obj is Edge)
            {
                Edge other = (Edge)obj;
                if ((this.v1 == other.v1) && (this.v2 == other.v2))
                    return (true);
                else
                    return (false);
            }
            else
                return (false);
        }
    }

    class Point3DComparer : IComparer<Point3D>
    {

        public int Compare(Point3D x, Point3D y)
        {
            return (x.X.CompareTo(y.X));
        }
    }
}
