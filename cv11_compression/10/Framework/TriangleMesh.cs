using System;
using System.Collections.Generic;
using System.Text;
using Meta.Numerics.Matrices;

namespace Framework
{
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
    public class TriangleMesh
    {
        private Point3D[] points;
        private Triangle[] triangles;
        private Point3D[] normals;
        private ColorRGBA[] colors;
        private Point3D[] vectors;

        public int[] initial, opposite;
        
        private BoundingBox boundingBox;

        public BoundingBox BoundingBox
        {
            get {
                if (boundingBox == null)
                    boundingBox = new BoundingBox(this.points);
                return boundingBox; }
            set { boundingBox = value; }
        }

        public Point3D[] Vectors
        {
            get { return vectors; }
            set { vectors = value; }
        }

        public Point3D[] Normals
        {
            get { return normals; }
            set { normals = value; }
        }

        public ColorRGBA[] Colors
        {
            get { return colors; }
            set { colors = value; }
        }

        public Point3D[] Points
        {
            get { return points; }
            set { points = value; }
        }

        public Triangle[] Triangles
        {
            get { return triangles; }
            set { triangles = value; }
        }

        public TriangleMesh()
        {
        }

        public override string ToString()
        {
            string str = this.GetType().FullName + ":\r\n";

            if (points != null)
            {
                str += "points: " + points.Length + "\r\n";
            }

            if (triangles != null)
            {
                str += "triangles: " + triangles.Length + "\r\n";
            }
            return str;
        }

        public Point3D TriangleNormal(int t)
        {
            Triangle triangle = triangles[t];

            Point3D v1 = points[triangle.V1];
            Point3D v2 = points[triangle.V2];
            Point3D v3 = points[triangle.V3];

            Point3D normal = (v3 - v1).CrossProduct(v2 - v1);
            return normal / normal.Abs();
        }

        public void CalculateNormals()
        {
            normals = new Point3D[points.Length];

            for (int i = 0; i < points.Length; i++)
            {
                normals[i] = new Point3D();
            }

            for (int t = 0; t < triangles.Length; t++)
            {
                Triangle triangle = triangles[t];

                Point3D normal = TriangleNormal(t);

                normals[triangle.V1] += normal;
                normals[triangle.V2] += normal;
                normals[triangle.V3] += normal;
            }

            for (int i = 0; i < points.Length; i++)
            {
                normals[i] /= normals[i].Abs();
            }
        }

        public TriangleMesh DeepCopy()
        {
            TriangleMesh result = new TriangleMesh();
            result.points = (Point3D[])this.points.Clone();
            result.triangles = (Triangle[])this.triangles.Clone();
            return (result);
        }


        #region UV mapping

        public TriangleMesh getFlat()
        {
            InitializeDataStructure();
            int[] indices = new int[points.Length];
            List<int> unknowns = new List<int>();
            List<int> knowns = new List<int>();

            int iu = 0; // index unknown
            int ik = 0; // index known
            for (int i = 0; i < points.Length; i++)
            {
                if (isOnBorder(i))
                {
                    // the vertex lies on the border, it should be assigned to knowns
                    indices[i] = ik;
                    knowns.Add(i);
                    ik++;
                }
                else
                {
                    // the vertex is in the inetrior, it belongs to unknowns
                    indices[i] = iu;
                    unknowns.Add(i);
                    iu++;
                }
            }

            // now we fix the border
            double[] knownU = new double[knowns.Count];
            double[] knownV = new double[knowns.Count];

            int firstBorderVertex = knowns[0];
            double angleStep = Math.PI * 2 / knowns.Count;
            knownU[indices[firstBorderVertex]] = 1;
            knownV[indices[firstBorderVertex]] = 0;
            int nextBorderVertex = nextVertexOnBorder(firstBorderVertex);
            int index = 1;
            while (nextBorderVertex != firstBorderVertex)
            {
                knownU[indices[nextBorderVertex]] = Math.Cos(angleStep * index);
                knownV[indices[nextBorderVertex]] = Math.Sin(angleStep * index);

                index++;
                nextBorderVertex = nextVertexOnBorder(nextBorderVertex);
            }

            // construct the matrix and righthandsides (for U and for V)
            SparseSquareMatrix matrix = new SparseSquareMatrix(unknowns.Count);
            ColumnVector rightU = new ColumnVector(unknowns.Count);
            ColumnVector rightV = new ColumnVector(unknowns.Count);
            for (int i = 0; i < unknowns.Count; i++)
            {
                index = unknowns[i];
                int[] neighbours = VV(index);

                double[] angles = new double[neighbours.Length];
                for (int j = 0; j < neighbours.Length; j++)
                {
                    int next = (j + 1) % neighbours.Length;
                    angles[j] = angle(neighbours[j], index, neighbours[next]);
                }

                double[] D = new double[neighbours.Length];
                double dsum = 0;
                for (int j = 0; j < D.Length; j++)
                {
                    int next = (j + 1) % neighbours.Length;
                    D[next] = (Math.Tan(angles[j] / 2) + Math.Tan(angles[next] / 2)) / ((points[index] - points[neighbours[next]]).Abs());
                    dsum += D[next];
                }

                for (int j = 0; j < neighbours.Length; j++)
                {
                    int n = neighbours[j];
                    double lambda = D[j] / dsum;
                    if (isOnBorder(n))
                    {
                        rightU[i] += knownU[indices[n]] * lambda;
                        rightV[i] += knownV[indices[n]] * lambda;
                    }
                    else
                        matrix[i, indices[n]] = -lambda;
                }
                matrix[i, i] = 1;
            }

            // solve
            ColumnVector solutionU = matrix.Solve(rightU);
            ColumnVector solutionV = matrix.Solve(rightV);

            // construct the result;
            TriangleMesh result = new TriangleMesh();
            result.triangles = this.triangles;

            result.points = new Point3D[this.points.Length];
            for (int i = 0; i < knowns.Count; i++)
            {
                Point3D p = new Point3D(knownU[i], knownV[i], 0);
                result.points[knowns[i]] = p;
            }

            for (int i = 0; i < unknowns.Count; i++)
            {
                Point3D p = new Point3D(solutionU[i], solutionV[i], 0);
                result.points[unknowns[i]] = p;
            }

            return (result);
        }

        private double angle(int p, int i, int p_2)
        {
            return (angle(points[p], points[i], points[p_2]));
        }

        // returns the angle between 3 points at p2
        private double angle(Point3D p1, Point3D p2, Point3D p3)
        {
            Point3D v1 = p1 - p2;
            Point3D v2 = p3 - p2;
            double cosine = v1.dotProduct(v2) / (v1.Abs() * v2.Abs());
            if (cosine > 1)
                cosine = 1;
            if (cosine < -1)
                cosine = -1;
            return (Math.Acos(cosine));
        }

        #endregion


        #region CornerTable

        // returns next corner
        private int n(int c)
        {
            if (c % 3 == 2)
                return (c - 2);
            else
                return (c + 1);
        }

        // returns previous corner
        private int p(int c)
        {
            if (c % 3 == 0)
                return (c + 2);
            else
                return (c - 1);
        }

        // returns vertex incident with a corner
        private int v(int c)
        {
            int t = c / 3;
            if ((c % 3) == 0)
                return (triangles[t].V1); // 3 * t     --> t.v1
            if ((c % 3) == 1)
                return (triangles[t].V2); // 3 * t + 1 --> t.v2
            if ((c % 3) == 2)
                return (triangles[t].V3); // 3 * t + 2 --> t.v3
            return (-1);
        }

        // returns vertices incident with a vertex
        public int[] VV(int vertex)
        {
            List<int> result = new List<int>();
            int initCorner = initial[vertex];

            result.Add(v(p(initCorner)));

            int o = opposite[n(initCorner)];
            while (o != -1)
            {
                if (n(o) == initCorner)
                    break;
                result.Add(v(o));
                o = opposite[p(o)];
            }

            if (o == -1)
            {
                // this seems to be a border vertex
                // lets assume it is not complex, i.e. that there are exactly two border edges
                // and lets move around the vertex in the opposite direction
                result.Add(v(n(initCorner)));

                o = opposite[p(initCorner)];
                while (o != -1)
                {
                    if (p(o) == initCorner)
                        break;
                    result.Add(v(o));
                    o = opposite[n(o)];
                }
            }

            return (result.ToArray());
        }

        // returns faces incident with a vertex
        public int[] VF(int vertex)
        {
            List<int> result = new List<int>();
            int initCorner = initial[vertex];

            result.Add(initCorner / 3);

            int o = opposite[n(initCorner)];
            while (o != -1)
            {
                if (n(o) == initCorner)
                    break;
                result.Add(o / 3);
                o = opposite[p(o)];
            }

            if (o == -1)
            {
                // this seems to be a border vertex
                // lets assume it is not complex, i.e. that there are exactly two border edges
                // and lets move around the vertex in the opposite direction                

                o = opposite[p(initCorner)];
                while (o != -1)
                {
                    if (p(o) == initCorner)
                        break;
                    result.Add(o / 3);
                    o = opposite[n(o)];
                }
            }

            return (result.ToArray());
        }

        // determines whether a vertex lies on the border
        public bool isOnBorder(int vertex)
        {
            // walk around the vertex and look for -1 in the corner table
            int initCorner = initial[vertex];
            int o = opposite[n(initCorner)];
            while (o != -1)
            {
                if (n(o) == initCorner)
                    break;
                o = opposite[p(o)];
            }

            return (o == -1);
        }

        // determines whether a vertex lies on the border
        public int nextVertexOnBorder(int vertex)
        {
            // walk around the vertex and look for -1 in the corner table
            int initCorner = initial[vertex];
            int o = opposite[n(initCorner)];

            if (o == -1)
                return (v(p(initCorner)));
            while (o != -1)
            {
                if (n(o) == initCorner)
                    break;
                int no = opposite[p(o)];
                if (no == -1)
                    return (v(o));
                o = no;
            }



            // this is not a border vertex!
            return (-1);
        }

        public void InitializeDataStructure()
        {
            if (opposite != null)
                return;

            Dictionary<Edge, int> dictionary = new Dictionary<Edge, int>();
            this.opposite = new int[this.triangles.Length * 3];
            for (int i = 0; i < opposite.Length; i++)
            {
                opposite[i] = -1;
            }
            this.initial = new int[this.points.Length];

            for (int i = 0; i < triangles.Length; i++)
            {
                Triangle t = triangles[i];

                Edge e = new Edge(t.V2, t.V3);
                int cornerIndex = 3 * i;
                ProcessEdge(dictionary, e, cornerIndex);
                initial[t.V1] = cornerIndex;

                e = new Edge(t.V3, t.V1);
                cornerIndex = 3 * i + 1;
                ProcessEdge(dictionary, e, cornerIndex);
                initial[t.V2] = cornerIndex;

                e = new Edge(t.V1, t.V2);
                cornerIndex = 3 * i + 2;
                ProcessEdge(dictionary, e, cornerIndex);
                initial[t.V3] = cornerIndex;
            }
        }

        // this is an auxiliarz function for the creation of the corner table
        // sees whether the edge is already in the dictionary. If it isn't, then it is added.
        private void ProcessEdge(Dictionary<Edge, int> dictionary, Edge e, int cornerIndex)
        {
            if (dictionary.ContainsKey(e))
            {
                int oppositeCornerIndex = dictionary[e];
                opposite[cornerIndex] = oppositeCornerIndex;
                opposite[oppositeCornerIndex] = cornerIndex;
                dictionary.Remove(e);
            }
            else
            {
                Edge reversed = new Edge(e.v2, e.v1);
                if (dictionary.ContainsKey(reversed))
                    throw new Exception("Non-manifold mesh at the input.");
                dictionary.Add(reversed, cornerIndex);
            }
        }
        #endregion


    }
}
