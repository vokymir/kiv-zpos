using System.Collections.Generic;
using System.Diagnostics;

/*
  copyright s-hull.org 2011
  released under the contributors beerware license

  contributors: Phil Atkin, Dr Sinclair.
*/
namespace Core.Delaunay
{
    internal class Triad
    {
        public int a, b, c;
        public int ab, bc, ac;

        public double circumcircleR2, circumcircleX, circumcircleY;

        public Triad(int x, int y, int z)
        {
            a = x; b = y; c = z; ab = -1; bc = -1; ac = -1;
            circumcircleR2 = -1;
        }

        public void Initialize(int a, int b, int c, int ab, int bc, int ac, List<DelaunayVertex> points)
        {
            this.a = a;
            this.b = b;
            this.c = c;
            this.ab = ab;
            this.bc = bc;
            this.ac = ac;

            FindCircumcirclePrecisely(points);
        }

        public void MakeClockwise(List<DelaunayVertex> points)
        {
            double centroidX = (points[a].x + points[b].x + points[c].x) / 3.0;
            double centroidY = (points[a].y + points[b].y + points[c].y) / 3.0;

            double dr0 = points[a].x - centroidX, dc0 = points[a].y - centroidY;
            double dx01 = points[b].x - points[a].x, dy01 = points[b].y - points[a].y;

            double df = -dx01 * dc0 + dy01 * dr0;
            if (df > 0)
            {
                int t = b;
                b = c;
                c = t;

                t = ab;
                ab = ac;
                ac = t;
            }
        }

        public bool FindCircumcirclePrecisely(List<DelaunayVertex> points)
        {
            DelaunayVertex pa = points[a], pb = points[b], pc = points[c];

            double xba = pb.x - pa.x;
            double yba = pb.y - pa.y;
            double xca = pc.x - pa.x;
            double yca = pc.y - pa.y;

            double balength = xba * xba + yba * yba;
            double calength = xca * xca + yca * yca;

            double D = xba * yca - yba * xca;
            if (D == 0)
            {
                circumcircleX = 0;
                circumcircleY = 0;
                circumcircleR2 = -1;
                return false;
            }

            double denominator = 0.5 / D;

            double xC = (yca * balength - yba * calength) * denominator;
            double yC = (xba * calength - xca * balength) * denominator;

            double radius2 = xC * xC + yC * yC;
            if (radius2 > 1e10 * balength || radius2 > 1e10 * calength)
            {
                circumcircleX = 0;
                circumcircleY = 0;
                circumcircleR2 = -1;
                return false;
            }

            circumcircleR2 = radius2;
            circumcircleX = pa.x + xC;
            circumcircleY = pa.y + yC;

            return true;
        }

        public bool InsideCircumcircle(DelaunayVertex p)
        {
            double dx = circumcircleX - p.x;
            double dy = circumcircleY - p.y;
            double r2 = dx * dx + dy * dy;
            return r2 < circumcircleR2;
        }

        public void ChangeAdjacentIndex(int fromIndex, int toIndex)
        {
            if (ab == fromIndex)
                ab = toIndex;
            else if (bc == fromIndex)
                bc = toIndex;
            else if (ac == fromIndex)
                ac = toIndex;
            else
                Debug.Assert(false);
        }

        public void FindAdjacency(int vertexIndex, int triangleIndex, out int indexOpposite, out int indexLeft, out int indexRight)
        {
            if (ab == triangleIndex)
            {
                indexOpposite = c;

                if (vertexIndex == a)
                {
                    indexLeft = ac;
                    indexRight = bc;
                }
                else
                {
                    indexLeft = bc;
                    indexRight = ac;
                }
            }
            else if (ac == triangleIndex)
            {
                indexOpposite = b;

                if (vertexIndex == a)
                {
                    indexLeft = ab;
                    indexRight = bc;
                }
                else
                {
                    indexLeft = bc;
                    indexRight = ab;
                }
            }
            else if (bc == triangleIndex)
            {
                indexOpposite = a;

                if (vertexIndex == b)
                {
                    indexLeft = ab;
                    indexRight = ac;
                }
                else
                {
                    indexLeft = ac;
                    indexRight = ab;
                }
            }
            else
            {
                Debug.Assert(false);
                indexOpposite = indexLeft = indexRight = 0;
            }
        }

        public override string ToString()
        {
            return string.Format("Triad vertices {0} {1} {2} ; edges {3} {4} {5}", a, b, c, ab, ac, bc);
        }
    }
}