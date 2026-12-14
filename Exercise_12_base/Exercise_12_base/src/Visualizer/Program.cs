using Core.Compression;
using Core.DataStructures;
using Core.IO;
using Core.PostProcessing;
using Core.Structures;
using MathNet.Numerics.Distributions;
using MathNet.Numerics.LinearAlgebra.Double;
using MathNet.Numerics.LinearAlgebra.Double.Solvers;
using MathNet.Numerics.LinearAlgebra.Solvers;
using System.Numerics;
using Visualizer;

namespace GeometryCompression
{
    public class Program
    {
        static void Main(string[] args)
        {
            IMeshImporter importer = MeshImporterFactory.Resolve("obj");
            string modelPath = args.Length > 0 ? args[0] : "Assets/Models/lion.obj";
            MeshData data = importer.Load(modelPath);

            int[] indices = data.Indices;
            Vertex[] source_vertices = data.Vertices;
            var vertices = source_vertices.Select(v => v.Clone()).ToArray();
            var lapl_vertices = source_vertices.Select(v => v.Clone()).ToArray();
            
            // Use LaplacianSmoother.CloneVertices(vertices) to make independent
            // copies (Array.Clone() shares the underlying coordinate arrays).
            
            CornerTable table = new CornerTable(indices, source_vertices.Length);
            NormalsGenerator.Apply(source_vertices, indices, NormalsMode.Smooth);
            NormalsGenerator.Apply(vertices, indices, NormalsMode.Smooth);
            NormalsGenerator.Apply(lapl_vertices, indices, NormalsMode.Smooth);

            var vtxs_quant = EdgebreakerTest(indices, source_vertices, table);

            Vertex[] vtxs = new Vertex[source_vertices.Length];
            for (int i = 0; i < vtxs_quant.Length; ++i)
            {
                var x = (float)r(vtxs_quant[i].x);
                var y = (float)r(vtxs_quant[i].y);
                var z = (float)r(vtxs_quant[i].z);

                vertices[i].Position = new Vector3(x,y,z);
            }

            if (true)
            {
                var V = lapl_vertices.Length;
                var anchorIndex = 0;
                var R = SparseMatrix.Create(V + 1, V, 0.0);

                for (int i = 0; i < V; i++)
                {
                    int[] neighbors = table.VV(i);
                    int n = neighbors.Length;

                    if (n == 0) continue;

                    R[i, i] = -1.0;
                    double weight = 1.0 / n;

                    for (int j = 0; j < n; j++)
                    {
                        R[i, neighbors[j]] = weight;
                    }
                }
                // last row
                R[V, anchorIndex] = 1.0;

                var X = DenseVector.Create(V, i => lapl_vertices[i].Position.X);
                var Y = DenseVector.Create(V, i => lapl_vertices[i].Position.Y);
                var Z = DenseVector.Create(V, i => lapl_vertices[i].Position.Z);

                var dX = R.Multiply(X);
                var dY = R.Multiply(Y);
                var dZ = R.Multiply(Z);

                int[] qX = new int[V + 1];
                int[] qY = new int[V + 1];
                int[] qZ = new int[V + 1];

                for (int i = 0; i < V + 1; i++)
                {
                    qX[i] = q(dX[i]);
                    qY[i] = q(dY[i]);
                    qZ[i] = q(dZ[i]);
                }

                MemoryStream m = new MemoryStream();
                var l = new List<int>();
                l.AddRange(qX);
                l.AddRange(qY);
                l.AddRange(qZ);
                ArithCoder.encode(l.ToArray(), m);
                Console.WriteLine("Laplace bytes: {0}", m.Position * 8 / vertices.Length);

                var dX_ = DenseVector.Create(V + 1, i => r(qX[i]));
                var dY_ = DenseVector.Create(V + 1, i => r(qY[i]));
                var dZ_ = DenseVector.Create(V + 1, i => r(qZ[i]));

                var Rt = R.Transpose();
                var A = Rt * R;

                if (false)
                {

                    var X_ = A.Solve(Rt * dX_);
                    Console.WriteLine("X");
                    var Y_ = A.Solve(Rt * dY_);
                    Console.WriteLine("Y");
                    var Z_ = A.Solve(Rt * dZ_);
                    Console.WriteLine("Z");

                    for (int i = 0; i < V; i++)
                    {
                        lapl_vertices[i].Position = new Vector3((float)X_[i], (float)Y_[i], (float)Z_[i]);
                    }
                }
            }

            VisualizerSession.Run(session =>
            {
                session.SetAnimation([source_vertices, vertices, lapl_vertices], [indices, indices, indices]);
            });
        }

        struct vec3 { public int x, y, z; }

        static vec3 add(vec3 a, vec3 b) { return new vec3 { x = a.x + b.x, y = a.y + b.y, z = a.z + b.z }; }
        static vec3 sub(vec3 a, vec3 b) { return new vec3 { x = a.x - b.x, y = a.y - b.y, z = a.z - b.z }; }

        static vec3[] EdgebreakerTest(int[] indices, Vertex[] vertices, CornerTable table)
        {
            vec3[] quant = new vec3[vertices.Length];
            vec3[] corrections = new vec3[vertices.Length];
            var on_init_triangle = (int t) => {
                {
                    var v_idx = table.v(t * 3);
                    var v = vertices[v_idx];
                    quant[v_idx] = new vec3 { x = q(v.Position.X), y = q(v.Position.Y), z = q(v.Position.Z) };
                    corrections[v_idx] = quant[v_idx];
                }
                var origin = quant[table.v(t * 3)];
                {
                    var v_idx = table.v(t * 3 + 1);
                    var v = vertices[v_idx];
                    quant[v_idx] = new vec3 { x = q(v.Position.X), y = q(v.Position.Y), z = q(v.Position.Z) };
                    corrections[v_idx] = sub(origin, quant[v_idx]);
                }
                {
                    var v_idx = table.v(t * 3 + 2);
                    var v = vertices[v_idx];
                    quant[v_idx] = new vec3 { x = q(v.Position.X), y = q(v.Position.Y), z = q(v.Position.Z) };
                    corrections[v_idx] = sub(origin, quant[v_idx]);
                }
            };

            var on_new_vertex = (int c) => {
                var B = quant[table.v(table.opposite[c])];
                var R = quant[table.v(table.n(c))];
                var L = quant[table.v(table.p(c))];

                var P = sub(add(L, R), B);
                var v_idx = table.v(c);
                var v = vertices[v_idx];
                quant[v_idx] = new vec3 { x = q(v.Position.X), y = q(v.Position.Y), z = q(v.Position.Z) };
                var V = quant[v_idx];
                

                var C = sub(V, P);
                corrections[v_idx] = C;

                var C_ = C;
                var V_ = add(P, C_);
                quant[v_idx] = V_;
            };

            List<OpCode> opCodes = Edgebreaker.Encode(indices, vertices.Length, table, on_init_triangle, on_new_vertex);

            Dictionary<OpCode, int> counts = new Dictionary<OpCode, int>
            {
                [OpCode.C] = 0,
                [OpCode.L] = 0,
                [OpCode.E] = 0,
                [OpCode.R] = 0,
                [OpCode.S] = 0
            };

            foreach (OpCode code in opCodes)
            {
                counts[code]++;
                Console.Write(code);
            }
            Console.WriteLine();

            Console.WriteLine("Code count: {0}", opCodes.Count);

            double entropy = 0;
            double count = opCodes.Count;

            foreach (var kvp in counts)
            {
                Console.WriteLine("{0}: {1}", kvp.Key, kvp.Value);
                if (kvp.Value > 0)
                {
                    double p = kvp.Value / count;
                    entropy += p * Math.Log(p, 2);
                }
            }

            entropy = -entropy;
            Console.WriteLine("Entropy: {0}", entropy);

            int[] flatArray = corrections.SelectMany(v => new[] { v.x, v.y, v.z }).ToArray();
            MemoryStream m = new MemoryStream();
            ArithCoder.encode(flatArray, m);
            Console.WriteLine("Bytes: {0}", m.Position * 8 / vertices.Length);

            return quant;
        }

        static double k = 0.01;
        static double ik = 1.0 / k;
        // quantize f into iteger
        static int q(double f)
        {
            return ((int)Math.Round(f * ik));
        }
        // reconstruct from integer i
        static double r(int i)
        {
            return (i * k);
        }
    }
}