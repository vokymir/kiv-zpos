using Core.DataStructures;
using Core.Structures;
using Meta.Numerics.Matrices;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace Core.PostProcessing
{
    public enum ParameterizationMode
    {
        Cotan,
        MeanValue
    }

    public static class MeshParameterizer
    {
        /// <summary>
        /// Parameterizes a disc-topology mesh onto the unit circle in the XY plane.
        /// </summary>
        public static (Vertex[] Vertices, int[] Indices) Parameterize(
            Vertex[] vertices,
            int[] indices,
            ParameterizationMode mode = ParameterizationMode.Cotan)
        {
            CornerTable table = new CornerTable(indices, vertices.Length);
            Vertex[] result = LaplacianSmoother.CloneVertices(vertices);

            List<int> border = new List<int>();
            Dictionary<int, int> unknownIndices = new Dictionary<int, int>();
            List<int> unknowns = new List<int>();

            // 1. Determining the border of the mesh
            GetBorderVertices(table, vertices.Length, unknownIndices, border);

            // 2. Classify inner vertices as unknowns
            for (int i = 0; i < vertices.Length; i++)
            {
                if (!unknownIndices.ContainsKey(i))
                {
                    unknownIndices[i] = unknowns.Count;
                    unknowns.Add(i);
                }
            }

            // 3. Map border vertices to unit circle
            MapBorderOnUnitCircle(result, border);

            // 4. Build a system of equations and right-hand sides
            SparseSquareMatrix L = new SparseSquareMatrix(unknowns.Count);
            ColumnVector u = new ColumnVector(unknowns.Count);
            ColumnVector v = new ColumnVector(unknowns.Count);

            for (int i = 0; i < unknowns.Count; i++)
            {
                int vertexIdx = unknowns[i];
                L[i, i] = -1.0;

                int[] neighbors = table.VV(vertexIdx);
                double[] weights = mode == ParameterizationMode.MeanValue
                    ? ComputeMeanValueWeights(vertices, vertexIdx, neighbors, out double weightSum)
                    : ComputeCotanWeightsDouble(vertices, vertexIdx, neighbors, out weightSum);

                for (int j = 0; j < neighbors.Length; j++)
                {
                    int neighborIdx = neighbors[j];

                    // lambda_ij = D_ij / Sum(D_ik)
                    double lambda = weights[j] / weightSum;
                    int neighborUnknownIdx = unknownIndices[neighborIdx];

                    if (neighborUnknownIdx == -1)
                    {
                        // Border vertices form the right-hand side vectors
                        u[i] -= lambda * result[neighborIdx].Position.X;
                        v[i] -= lambda * result[neighborIdx].Position.Y;
                    }
                    else
                    {
                        // Coefficients of unknown vertices form the matrix of the system
                        L[i, neighborUnknownIdx] = lambda;
                    }
                }
            }

            // 5. Solving the system
            ColumnVector x = L.Solve(u);
            ColumnVector y = L.Solve(v);

            for (int i = 0; i < unknowns.Count; i++)
            {
                int vertexIdx = unknowns[i];
                result[vertexIdx].Position = new Vector3((float)x[i], (float)y[i], 0f);
            }

            // Recalculate normals for the flattened, parameterized mesh
            NormalsGenerator.Apply(result, indices, NormalsMode.Smooth);

            return (result, indices);
        }

        private static double[] ComputeCotanWeightsDouble(
            Vertex[] vertices,
            int vertexIdx,
            int[] neighbors,
            out double weightSum)
        {
            float[] floatWeights = LaplacianGenerator.ComputeCotanWeights(
                vertices, vertexIdx, neighbors, out float floatSum);

            double[] weights = new double[floatWeights.Length];
            for (int i = 0; i < floatWeights.Length; i++)
                weights[i] = floatWeights[i];

            weightSum = floatSum;
            return weights;
        }

        /// <summary>
        /// Floater's Mean Value Coordinates weights (strictly positive, preventing UV foldovers).
        /// </summary>
        private static double[] ComputeMeanValueWeights(
            Vertex[] vertices,
            int vertexIdx,
            int[] neighbors,
            out double weightSum)
        {
            int n = neighbors.Length;
            double[] angles = new double[n];
            Vector3 center = vertices[vertexIdx].Position;

            for (int j = 0; j < n; j++)
            {
                int next = (j + 1) % n;
                angles[j] = LaplacianGenerator.Angle(
                    vertices[neighbors[j]].Position,
                    center,
                    vertices[neighbors[next]].Position);
            }

            double[] weights = new double[n];
            weightSum = 0.0;

            for (int j = 0; j < n; j++)
            {
                int next = (j + 1) % n;
                double dist = Vector3.Distance(center, vertices[neighbors[next]].Position);
                double w = (Math.Tan(angles[j] * 0.5) + Math.Tan(angles[next] * 0.5)) / dist;
                weights[next] = w;
                weightSum += w;
            }

            return weights;
        }

        private static void GetBorderVertices(
            CornerTable table,
            int vertexCount,
            Dictionary<int, int> unknownIndices,
            List<int> border)
        {
            int firstBorder = -1;
            for (int i = 0; i < vertexCount; i++)
            {
                if (table.IsOnBorder(i))
                {
                    firstBorder = i;
                    break;
                }
            }

            if (firstBorder == -1)
                throw new InvalidOperationException("Input mesh has no border vertices.");

            int current = firstBorder;
            do
            {
                border.Add(current);
                unknownIndices[current] = -1;

                int[] neighbors = table.VV(current);
                if (neighbors.Length == 0)
                    break;

                // CornerTable.VV orders neighbors starting with the outgoing boundary edge
                current = neighbors[0];
            } while (current != firstBorder && !unknownIndices.ContainsKey(current));
        }

        private static void MapBorderOnUnitCircle(Vertex[] vertices, List<int> border)
        {
            float angleStep = 2f * MathF.PI / border.Count;
            for (int i = 0; i < border.Count; i++)
            {
                float angle = i * angleStep;
                vertices[border[i]].Position = new Vector3(
                    MathF.Cos(angle),
                    MathF.Sin(angle),
                    0f);
            }
        }
    }
}