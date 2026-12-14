using MathNet.Numerics.Distributions;
using System.Collections.Generic;
using System.Numerics;

namespace Core.Delaunay
{
    public static class DelaunayTriangulator
    {
        public static int[] Build(Vector3[] points)
        {
            List<DelaunayVertex> verts = new List<DelaunayVertex>(points.Length);
            foreach (Vector3 p in points)
                verts.Add(new DelaunayVertex(p));

            Triangulator tgr = new Triangulator();
            List<Triad> triads = tgr.Triangulation(verts);

            int[] indices = new int[triads.Count * 3];
            for (int i = 0; i < triads.Count; i++)
            {
                indices[i * 3] = triads[i].a;
                indices[i * 3 + 1] = triads[i].b;
                indices[i * 3 + 2] = triads[i].c;
            }

            return indices;
        }
    }
}