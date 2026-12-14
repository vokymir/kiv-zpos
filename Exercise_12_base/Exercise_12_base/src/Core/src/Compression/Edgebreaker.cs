using Core.DataStructures;
using System;
using System.Collections.Generic;

namespace Core.Compression
{
    public enum OpCode
    {
        C, L, E, R, S
    }

    public static class Edgebreaker
    {
        /// <summary>
        /// Traverses a closed manifold triangle mesh using Edgebreaker and returns the opcode sequence.
        /// </summary>
        /// <param name="indices">Triangle index buffer (3 indices per triangle).</param>
        /// <param name="vertexCount">Total number of vertices in the mesh.</param>
        /// <param name="table">Prebuilt CornerTable for the mesh.</param>
        /// <param name="onInitialTriangle">
        /// Optional callback invoked with the triangle index when a new connected component starts.
        /// </param>
        /// <param name="onNewVertex">
        /// Optional callback invoked on each C opcode with the corner incident to the newly visited vertex.
        /// </param>
        public static List<OpCode> Encode(
            int[] indices,
            int vertexCount,
            CornerTable table,
            Action<int>? onInitialTriangle = null,
            Action<int>? onNewVertex = null)
        {
            int triangleCount = indices.Length / 3;
            List<OpCode> result = new List<OpCode>(triangleCount);
            bool[] conqueredVertices = new bool[vertexCount];
            bool[] conqueredTriangles = new bool[triangleCount];
            int conqueredTriangleCount = 0;

            Queue<int> workQueue = new Queue<int>();

            while (conqueredTriangleCount < triangleCount)
            {
                // Select the first unconquered triangle to start a connected component
                int initTriangle = 0;
                while (conqueredTriangles[initTriangle])
                {
                    initTriangle++;
                }

                onInitialTriangle?.Invoke(initTriangle);

                conqueredTriangles[initTriangle] = true;
                conqueredVertices[indices[3 * initTriangle]] = true;
                conqueredVertices[indices[3 * initTriangle + 1]] = true;
                conqueredVertices[indices[3 * initTriangle + 2]] = true;
                conqueredTriangleCount++;

                workQueue.Enqueue(3 * initTriangle);
                int gate = -1;

                while (workQueue.Count > 0 || gate != -1)
                {
                    if (gate == -1)
                    {
                        gate = workQueue.Dequeue();
                    }

                    int oppositeCorner = table.opposite[gate];
                    if (oppositeCorner == -1)
                    {
                        throw new InvalidOperationException("Edgebreaker expects a closed manifold mesh without boundary edges.");
                    }

                    int oppositeTriangle = oppositeCorner / 3;
                    if (conqueredTriangles[oppositeTriangle])
                    {
                        gate = -1;
                        continue;
                    }

                    int oppositeVertex = table.v(oppositeCorner);
                    conqueredTriangles[oppositeTriangle] = true;
                    conqueredTriangleCount++;

                    if (!conqueredVertices[oppositeVertex])
                    {
                        // C: tip vertex has not been conquered yet
                        result.Add(OpCode.C);
                        conqueredVertices[oppositeVertex] = true;

                        onNewVertex?.Invoke(oppositeCorner);

                        gate = table.n(oppositeCorner);
                    }
                    else
                    {
                        int rightOpp = table.opposite[table.n(oppositeCorner)];
                        int leftOpp = table.opposite[table.p(oppositeCorner)];
                        if (rightOpp == -1 || leftOpp == -1)
                        {
                            throw new InvalidOperationException("Edgebreaker expects a closed manifold mesh without boundary edges.");
                        }

                        int rightTriangle = rightOpp / 3;
                        int leftTriangle = leftOpp / 3;

                        if (conqueredTriangles[leftTriangle])
                        {
                            if (conqueredTriangles[rightTriangle])
                            {
                                // E
                                result.Add(OpCode.E);
                                gate = -1;
                            }
                            else
                            {
                                // L
                                result.Add(OpCode.L);
                                gate = table.n(oppositeCorner);
                            }
                        }
                        else if (conqueredTriangles[rightTriangle])
                        {
                            // R
                            result.Add(OpCode.R);
                            gate = table.p(oppositeCorner);
                        }
                        else
                        {
                            // S
                            result.Add(OpCode.S);
                            gate = table.n(oppositeCorner);
                            workQueue.Enqueue(table.p(oppositeCorner));
                        }
                    }
                }
            }

            return result;
        }
    }
}