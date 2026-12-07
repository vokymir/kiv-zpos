using System.Collections.Generic;

/*
  copyright s-hull.org 2011
  released under the contributors beerware license

  contributors: Phil Atkin, Dr Sinclair.
*/
namespace Core.Delaunay
{
    internal class HullVertex : DelaunayVertex
    {
        public int pointsIndex;
        public int triadIndex;

        public HullVertex(List<DelaunayVertex> points, int pointIndex)
        {
            x = points[pointIndex].x;
            y = points[pointIndex].y;
            pointsIndex = pointIndex;
            triadIndex = 0;
        }
    }

    internal class Hull : List<HullVertex>
    {
        private int NextIndex(int index)
        {
            if (index == Count - 1)
                return 0;
            else
                return index + 1;
        }

        public void VectorToNext(int index, out double dx, out double dy)
        {
            DelaunayVertex et = this[index], en = this[NextIndex(index)];

            dx = en.x - et.x;
            dy = en.y - et.y;
        }

        public bool EdgeVisibleFrom(int index, double dx, double dy)
        {
            VectorToNext(index, out double idx, out double idy);

            double crossProduct = -dy * idx + dx * idy;
            return crossProduct < 0;
        }

        public bool EdgeVisibleFrom(int index, DelaunayVertex point)
        {
            VectorToNext(index, out double idx, out double idy);

            double dx = point.x - this[index].x;
            double dy = point.y - this[index].y;

            double crossProduct = -dy * idx + dx * idy;
            return crossProduct < 0;
        }
    }
}