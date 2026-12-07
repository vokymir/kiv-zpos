using Core.DataStructures;
using Core.IO;
using Core.PostProcessing;
using Core.Structures;
using Meta.Numerics.Matrices;
using System.Collections.Generic;
using System.Numerics;
using Visualizer;

namespace MeshEditing
{
    public class Program
    {
        enum CLERS {C,L,E,R,S };
        static void Main(string[] args)
        {
            IMeshImporter importer = MeshImporterFactory.Resolve("obj");
            string modelPath = args.Length > 0 ? args[0] : "Assets/Models/lion.obj";
            MeshData data = importer.Load(modelPath);

            int[] indices = data.Indices;
            CornerTable table = new CornerTable(indices, data.Vertices.Length);

            // DO EDGEBREAKER

            var result = new List<CLERS>();
            var n_tris = data.Indices.Length / 3;
            var n_vtxs = data.Vertices.Length;

            var conquered_vertices = new bool[n_vtxs];
            var conquered_triangles = new bool[n_tris];

            var gate_stack = new Stack<int>();

            // 1)
            var curr_gate = 2;
            var curr_tri = curr_gate/3;
            // 2)
            conquered_triangles[curr_tri] = true;
            conquered_vertices[table.v(curr_gate)] = true;
            conquered_vertices[table.v(table.n(curr_gate))] = true;
            conquered_vertices[table.v(table.p(curr_gate))] = true;
            // 3)
            gate_stack.Push(curr_gate);
            // 4)
            while (gate_stack.Count > 0)
            {
                // a)
                curr_gate = gate_stack.Pop();
                // b)
                var v = table.opposite[curr_gate];
                var gs = table.n(v);
                var ge = table.p(v);

                conquered_triangles[v / 3] = true;
                // c)
                if (conquered_vertices[table.v(v)] == false)
                {
                    // i)
                    result.Add(CLERS.C);
                    // ii)
                    conquered_vertices[table.v(v)] = true;
                    // iii)
                    gate_stack.Push(gs);
                    // iv)
                    continue;
                }
                // d)
                var left_triangle_conquered = table.opposite[ge] < 0 || conquered_triangles[table.opposite[ge] / 3];
                var right_triangle_conquered = table.opposite[gs] < 0 || conquered_triangles[table.opposite[gs] / 3];

                // i)
                if (left_triangle_conquered && !right_triangle_conquered)
                {
                    // 1)
                    result.Add(CLERS.L);
                    // 2)
                    gate_stack.Push(gs);
                    // 3)
                    continue;
                }

                // ii)
                if (!left_triangle_conquered && right_triangle_conquered)
                {
                    // 1)
                    result.Add(CLERS.R);
                    // 2)
                    gate_stack.Push(ge);
                    // 3)
                    continue;
                }

                // iii)
                if (left_triangle_conquered && right_triangle_conquered)
                {
                    // 1)
                    result.Add(CLERS.E);
                    // 2)
                    continue;
                }

                // iv)
                if (!left_triangle_conquered && !right_triangle_conquered)
                {
                    // 1)
                    result.Add(CLERS.S);
                    // 3) !that's correct!
                    gate_stack.Push(ge);
                    // 2)
                    gate_stack.Push(gs);
                    // 4)
                    continue;
                }
            }

            var counts = Enum.GetValues<CLERS>()
                .ToDictionary(
                    key => key,
                    key => result.Count(item => item == key)
                );

            var invalid_conquer_triangles = conquered_triangles.Contains(false);
            var invalid_conquer_vertices = conquered_vertices.Contains(false);
            var invalid_opcodes = result.Count != n_tris - 1;
            var invalid_C_opcodes = counts[CLERS.C] != n_vtxs - 3;

            Console.WriteLine($"Next line are checks. Should all be false (true == failing check)\n{invalid_conquer_triangles}\t{invalid_conquer_vertices}\t{invalid_opcodes}\t{invalid_C_opcodes}");

            Console.WriteLine($"C: {counts[CLERS.C]}");
            Console.WriteLine($"L: {counts[CLERS.L]}");
            Console.WriteLine($"E: {counts[CLERS.E]}");
            Console.WriteLine($"R: {counts[CLERS.R]}");
            Console.WriteLine($"S: {counts[CLERS.S]}");

            double entropy = 0;
            foreach(var item in counts)
            {
                var p_i = item.Value / (double)result.Count;
                if (p_i <= 0) { continue;}
                entropy += -p_i * Math.Log2(p_i);
            }
            Console.WriteLine($"Entropy: {entropy}");

            foreach(var item in result)
            {
                Console.Write(item);
            }
            Console.WriteLine();
        }
    }
}