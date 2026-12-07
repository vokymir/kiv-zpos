using System;
using System.Collections.Generic;
using System.Text;
using Framework;

/*
  copyright s-hull.org 2011
  released under the contributors beerware license

  contributors: Phil Atkin, Dr Sinclair.
*/
namespace Delaunay
{
    internal class Vertex
    {
        public double x, y;

        protected Vertex() { }

        public Vertex(double x, double y) 
        {
            this.x = x; this.y = y;
        }

        public Vertex(Point3D point)
        {
            x = point.X;
            y = point.Y;
        }

        public double distance2To(Vertex other)
        {
            double dx = x - other.x;
            double dy = y - other.y;
            return dx * dx + dy * dy;
        }

        public double distanceTo(Vertex other)
        {
            return Math.Sqrt(distance2To(other));
        }

        public override string ToString()
        {
            return string.Format("({0},{1})", x, y);
        }

        public static implicit operator Vertex(Point3D point)
        {
            return new Vertex(point.X, point.Y);
        }

        public static implicit operator Point3D(Vertex vertex)
        {
            return new Point3D(vertex.x, vertex.y, 0);
        }
    }

}
