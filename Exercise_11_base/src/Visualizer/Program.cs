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
        static void Main(string[] args)
        {
            IMeshImporter importer = MeshImporterFactory.Resolve("obj");
            string modelPath = args.Length > 0 ? args[0] : "Assets/Models/lion.obj";
            MeshData data = importer.Load(modelPath);

            int[] indices = data.Indices;
            CornerTable table = new CornerTable(indices, data.Vertices.Length);

            Vertex[] original = LaplacianSmoother.CloneVertices(data.Vertices);
            NormalsGenerator.Apply(original, indices, NormalsMode.Smooth);

            Vertex[] editingTutte = LaplacianSmoother.CloneVertices(original);
            Vertex[] editingCotan = LaplacianSmoother.CloneVertices(original);

            EditingTutte(editingTutte, indices, table);
            EditingCotan(editingCotan, indices, table);

            // Frame 0: Original, Frame 1: Tutte, Frame 2: Cotan (switch with Left/Right arrows)
            VisualizerSession.Run(session =>
            {
                session.SetAnimation(
                    [original, editingTutte, editingCotan],
                    [indices, indices, indices]
                );
            });
        }

        public static void EditingTutte(Vertex[] vertices, int[] indices, CornerTable table)
        {
            // TODO: Implement mesh editing using Tutte Laplacian.
            // Fix all vertices with Y < -1.5, move vertices 1560 and 1892 as effectors,
            // solve the overdetermined system in the least squares sense, and recompute normals.
        }

        public static void EditingCotan(Vertex[] vertices, int[] indices, CornerTable table)
        {
            // TODO: Implement mesh editing using Cotangent Laplacian.
        }
    }
}