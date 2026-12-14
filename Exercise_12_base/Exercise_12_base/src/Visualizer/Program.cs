using Core.Compression;
using Core.DataStructures;
using Core.IO;
using Core.PostProcessing;
using Core.Structures;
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
            Vertex[] vertices = data.Vertices;
            
            // Use LaplacianSmoother.CloneVertices(vertices) to make independent
            // copies (Array.Clone() shares the underlying coordinate arrays).
            
            CornerTable table = new CornerTable(indices, vertices.Length);
            NormalsGenerator.Apply(vertices, indices, NormalsMode.Smooth);

            EdgebreakerTest(indices, vertices.Length, table);

            VisualizerSession.Run(session =>
            {
                session.SetAnimation([vertices], [indices]);
            });
        }

        static void EdgebreakerTest(int[] indices, int vertexCount, CornerTable table)
        {
            List<OpCode> opCodes = Edgebreaker.Encode(indices, vertexCount, table);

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
        }
    }
}