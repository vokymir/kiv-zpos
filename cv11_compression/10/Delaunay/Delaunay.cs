using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using Framework;

namespace Delaunay
{
    public class Delaunay
    {
        public static Triangle[] Build(Point3D[] points)
        {
            List<Vertex> verts = new List<Vertex>();

            foreach (Point3D p in points) verts.Add(p);

            Triangulator tgr = new Triangulator();

            List<Triad> triads = tgr.Triangulation(verts);

            Triangle[] triangles = new Triangle[triads.Count];

            for (int i = 0; i < triangles.Length; i++) triangles[i] = triads[i];

            return triangles;
        }
    }
}
