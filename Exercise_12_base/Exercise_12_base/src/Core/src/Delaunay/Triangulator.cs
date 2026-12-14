using System;
using System.Collections.Generic;
using System.Diagnostics;

/*
  copyright s-hull.org 2011
  released under the contributors beerware license

  contributors: Phil Atkin, Dr Sinclair.
*/
namespace Core.Delaunay
{
    internal class Triangulator
    {
        private List<DelaunayVertex> points = null!;

        public double fraction = 0.3;

        private void Analyse(List<DelaunayVertex> suppliedPoints, Hull hull, List<Triad> triads, bool rejectDuplicatePoints, bool hullOnly)
        {
            if (suppliedPoints.Count < 3)
                throw new ArgumentException("Number of points supplied must be >= 3");

            this.points = suppliedPoints;
            int nump = points.Count;

            double[] distance2ToCentre = new double[nump];
            int[] sortedIndices = new int[nump];

            for (int k = 0; k < nump; k++)
            {
                distance2ToCentre[k] = points[0].distance2To(points[k]);
                sortedIndices[k] = k;
            }

            Array.Sort(distance2ToCentre, sortedIndices);

            if (rejectDuplicatePoints)
            {
                for (int k = nump - 2; k >= 0; k--)
                {
                    if ((points[sortedIndices[k]].x == points[sortedIndices[k + 1]].x) &&
                        (points[sortedIndices[k]].y == points[sortedIndices[k + 1]].y))
                    {
                        Array.Copy(sortedIndices, k + 2, sortedIndices, k + 1, nump - k - 2);
                        Array.Copy(distance2ToCentre, k + 2, distance2ToCentre, k + 1, nump - k - 2);
                        nump--;
                    }
                }
            }

            Debug.WriteLine((points.Count - nump) + " duplicate points rejected");

            if (nump < 3)
                throw new ArgumentException("Number of unique points supplied must be >= 3");

            int mid = -1;
            double romin2 = double.MaxValue, circumCentreX = 0, circumCentreY = 0;

            Triad tri = new Triad(sortedIndices[0], sortedIndices[1], 2);
            for (int kc = 2; kc < nump; kc++)
            {
                tri.c = sortedIndices[kc];
                if (tri.FindCircumcirclePrecisely(points) && tri.circumcircleR2 < romin2)
                {
                    mid = kc;
                    romin2 = tri.circumcircleR2;
                    circumCentreX = tri.circumcircleX;
                    circumCentreY = tri.circumcircleY;
                }
                else if (romin2 * 4 < distance2ToCentre[kc])
                    break;
            }

            if (mid != 2)
            {
                int indexMid = sortedIndices[mid];
                double distance2Mid = distance2ToCentre[mid];

                Array.Copy(sortedIndices, 2, sortedIndices, 3, mid - 2);
                Array.Copy(distance2ToCentre, 2, distance2ToCentre, 3, mid - 2);
                sortedIndices[2] = indexMid;
                distance2ToCentre[2] = distance2Mid;
            }

            tri.c = sortedIndices[2];
            tri.MakeClockwise(points);
            tri.FindCircumcirclePrecisely(points);

            triads.Add(tri);
            hull.Add(new HullVertex(points, tri.a));
            hull.Add(new HullVertex(points, tri.b));
            hull.Add(new HullVertex(points, tri.c));

            DelaunayVertex centre = new DelaunayVertex(circumCentreX, circumCentreY);
            for (int k = 3; k < nump; k++)
                distance2ToCentre[k] = points[sortedIndices[k]].distance2To(centre);

            Array.Sort(distance2ToCentre, sortedIndices, 3, nump - 3);

            int numt = 0;
            for (int k = 3; k < nump; k++)
            {
                int pointsIndex = sortedIndices[k];
                HullVertex ptx = new HullVertex(points, pointsIndex);

                double dx = ptx.x - hull[0].x, dy = ptx.y - hull[0].y;

                int numh = hull.Count;
                List<int> pidx = new List<int>(), tridx = new List<int>();
                int hidx;

                if (hull.EdgeVisibleFrom(0, dx, dy))
                {
                    hidx = 0;

                    if (hull.EdgeVisibleFrom(numh - 1, dx, dy))
                    {
                        pidx.Add(hull[numh - 1].pointsIndex);
                        tridx.Add(hull[numh - 1].triadIndex);

                        for (int h = 0; h < numh - 1; h++)
                        {
                            pidx.Add(hull[h].pointsIndex);
                            tridx.Add(hull[h].triadIndex);
                            if (hull.EdgeVisibleFrom(h, ptx))
                            {
                                hull.RemoveAt(h);
                                h--;
                                numh--;
                            }
                            else
                            {
                                hull.Insert(0, ptx);
                                numh++;
                                break;
                            }
                        }

                        for (int h = numh - 2; h > 0; h--)
                        {
                            if (hull.EdgeVisibleFrom(h, ptx))
                            {
                                pidx.Insert(0, hull[h].pointsIndex);
                                tridx.Insert(0, hull[h].triadIndex);
                                hull.RemoveAt(h + 1);
                            }
                            else
                                break;
                        }
                    }
                    else
                    {
                        hidx = 1;
                        tridx.Add(hull[0].triadIndex);
                        pidx.Add(hull[0].pointsIndex);

                        for (int h = 1; h < numh; h++)
                        {
                            pidx.Add(hull[h].pointsIndex);
                            tridx.Add(hull[h].triadIndex);
                            if (hull.EdgeVisibleFrom(h, ptx))
                            {
                                hull.RemoveAt(h);
                                h--;
                                numh--;
                            }
                            else
                            {
                                hull.Insert(h, ptx);
                                break;
                            }
                        }
                    }
                }
                else
                {
                    int e1 = -1, e2 = numh;
                    for (int h = 1; h < numh; h++)
                    {
                        if (hull.EdgeVisibleFrom(h, ptx))
                        {
                            if (e1 < 0)
                                e1 = h;
                        }
                        else
                        {
                            if (e1 > 0)
                            {
                                e2 = h;
                                break;
                            }
                        }
                    }

                    if (e2 < numh)
                    {
                        for (int e = e1; e <= e2; e++)
                        {
                            pidx.Add(hull[e].pointsIndex);
                            tridx.Add(hull[e].triadIndex);
                        }
                    }
                    else
                    {
                        for (int e = e1; e < e2; e++)
                        {
                            pidx.Add(hull[e].pointsIndex);
                            tridx.Add(hull[e].triadIndex);
                        }
                        pidx.Add(hull[0].pointsIndex);
                    }

                    if (e1 < e2 - 1)
                        hull.RemoveRange(e1 + 1, e2 - e1 - 1);

                    hull.Insert(e1 + 1, ptx);
                    hidx = e1 + 1;
                }

                if (hullOnly)
                    continue;

                int a = pointsIndex;
                int npx = pidx.Count - 1;
                numt = triads.Count;
                int T0 = numt;

                for (int p = 0; p < npx; p++)
                {
                    Triad trx = new Triad(a, pidx[p], pidx[p + 1]);
                    trx.FindCircumcirclePrecisely(points);

                    trx.bc = tridx[p];
                    if (p > 0)
                        trx.ab = numt - 1;
                    trx.ac = numt + 1;

                    Triad txx = triads[tridx[p]];
                    if ((trx.b == txx.a && trx.c == txx.b) || (trx.b == txx.b && trx.c == txx.a))
                        txx.ab = numt;
                    else if ((trx.b == txx.a && trx.c == txx.c) || (trx.b == txx.c && trx.c == txx.a))
                        txx.ac = numt;
                    else if ((trx.b == txx.b && trx.c == txx.c) || (trx.b == txx.c && trx.c == txx.b))
                        txx.bc = numt;

                    triads.Add(trx);
                    numt++;
                }

                triads[numt - 1].ac = -1;

                hull[hidx].triadIndex = numt - 1;
                if (hidx > 0)
                    hull[hidx - 1].triadIndex = T0;
                else
                {
                    numh = hull.Count;
                    hull[numh - 1].triadIndex = T0;
                }
            }
        }

        public List<Triad> Triangulation(List<DelaunayVertex> points, bool rejectDuplicatePoints = false)
        {
            List<Triad> triads = new List<Triad>();
            Hull hull = new Hull();

            Analyse(points, hull, triads, rejectDuplicatePoints, false);

            int numt = triads.Count;
            bool[] idsA = new bool[numt];
            bool[] idsB = new bool[numt];

            int flipped = FlipTriangles(triads, idsA);

            int iterations = 1;
            while (flipped > (int)(fraction * numt) && iterations < 1000)
            {
                if ((iterations & 1) == 1)
                    flipped = FlipTriangles(triads, idsA, idsB);
                else
                    flipped = FlipTriangles(triads, idsB, idsA);

                iterations++;
            }

            Set<int> idSetA = new Set<int>(), idSetB = new Set<int>();
            flipped = FlipTriangles(triads, ((iterations & 1) == 1) ? idsA : idsB, idSetA);

            iterations = 1;
            while (flipped > 0 && iterations < 2000)
            {
                if ((iterations & 1) == 1)
                    flipped = FlipTriangles(triads, idSetA, idSetB);
                else
                    flipped = FlipTriangles(triads, idSetB, idSetA);

                iterations++;
            }

            return triads;
        }

        private bool FlipTriangle(List<Triad> triads, int triadIndexToTest, out int triadIndexFlipped)
        {
            int oppositeVertex = 0, edge1, edge2, edge3 = 0, edge4 = 0;
            triadIndexFlipped = 0;

            Triad tri = triads[triadIndexToTest];

            if (tri.bc >= 0)
            {
                triadIndexFlipped = tri.bc;
                Triad t2 = triads[triadIndexFlipped];
                t2.FindAdjacency(tri.b, triadIndexToTest, out oppositeVertex, out edge3, out edge4);
                if (tri.InsideCircumcircle(points[oppositeVertex]))
                {
                    edge1 = tri.ab;
                    edge2 = tri.ac;
                    if (edge1 != edge3 && edge2 != edge4)
                    {
                        int tria = tri.a, trib = tri.b, tric = tri.c;
                        tri.Initialize(tria, trib, oppositeVertex, edge1, edge3, triadIndexFlipped, points);
                        t2.Initialize(tria, tric, oppositeVertex, edge2, edge4, triadIndexToTest, points);

                        if (edge3 >= 0)
                            triads[edge3].ChangeAdjacentIndex(triadIndexFlipped, triadIndexToTest);
                        if (edge2 >= 0)
                            triads[edge2].ChangeAdjacentIndex(triadIndexToTest, triadIndexFlipped);
                        return true;
                    }
                }
            }

            if (tri.ab >= 0)
            {
                triadIndexFlipped = tri.ab;
                Triad t2 = triads[triadIndexFlipped];
                t2.FindAdjacency(tri.a, triadIndexToTest, out oppositeVertex, out edge3, out edge4);
                if (tri.InsideCircumcircle(points[oppositeVertex]))
                {
                    edge1 = tri.ac;
                    edge2 = tri.bc;
                    if (edge1 != edge3 && edge2 != edge4)
                    {
                        int tria = tri.a, trib = tri.b, tric = tri.c;
                        tri.Initialize(tric, tria, oppositeVertex, edge1, edge3, triadIndexFlipped, points);
                        t2.Initialize(tric, trib, oppositeVertex, edge2, edge4, triadIndexToTest, points);

                        if (edge3 >= 0)
                            triads[edge3].ChangeAdjacentIndex(triadIndexFlipped, triadIndexToTest);
                        if (edge2 >= 0)
                            triads[edge2].ChangeAdjacentIndex(triadIndexToTest, triadIndexFlipped);
                        return true;
                    }
                }
            }

            if (tri.ac >= 0)
            {
                triadIndexFlipped = tri.ac;
                Triad t2 = triads[triadIndexFlipped];
                t2.FindAdjacency(tri.a, triadIndexToTest, out oppositeVertex, out edge3, out edge4);
                if (tri.InsideCircumcircle(points[oppositeVertex]))
                {
                    edge1 = tri.ab;
                    edge2 = tri.bc;
                    if (edge1 != edge3 && edge2 != edge4)
                    {
                        int tria = tri.a, trib = tri.b, tric = tri.c;
                        tri.Initialize(trib, tria, oppositeVertex, edge1, edge3, triadIndexFlipped, points);
                        t2.Initialize(trib, tric, oppositeVertex, edge2, edge4, triadIndexToTest, points);

                        if (edge3 >= 0)
                            triads[edge3].ChangeAdjacentIndex(triadIndexFlipped, triadIndexToTest);
                        if (edge2 >= 0)
                            triads[edge2].ChangeAdjacentIndex(triadIndexToTest, triadIndexFlipped);
                        return true;
                    }
                }
            }

            return false;
        }

        private int FlipTriangles(List<Triad> triads, bool[] idsFlipped)
        {
            int numt = triads.Count;
            Array.Clear(idsFlipped, 0, numt);

            int flipped = 0;
            for (int t = 0; t < numt; t++)
            {
                if (FlipTriangle(triads, t, out int t2))
                {
                    flipped += 2;
                    idsFlipped[t] = true;
                    idsFlipped[t2] = true;
                }
            }

            return flipped;
        }

        private int FlipTriangles(List<Triad> triads, bool[] idsToTest, bool[] idsFlipped)
        {
            int numt = triads.Count;
            Array.Clear(idsFlipped, 0, numt);

            int flipped = 0;
            for (int t = 0; t < numt; t++)
            {
                if (idsToTest[t] && FlipTriangle(triads, t, out int t2))
                {
                    flipped += 2;
                    idsFlipped[t] = true;
                    idsFlipped[t2] = true;
                }
            }

            return flipped;
        }

        private int FlipTriangles(List<Triad> triads, bool[] idsToTest, Set<int> idsFlipped)
        {
            int numt = triads.Count;
            idsFlipped.Clear();

            int flipped = 0;
            for (int t = 0; t < numt; t++)
            {
                if (idsToTest[t] && FlipTriangle(triads, t, out int t2))
                {
                    flipped += 2;
                    idsFlipped.Add(t);
                    idsFlipped.Add(t2);
                }
            }

            return flipped;
        }

        private int FlipTriangles(List<Triad> triads, Set<int> idsToTest, Set<int> idsFlipped)
        {
            int flipped = 0;
            idsFlipped.Clear();

            foreach (int t in idsToTest)
            {
                if (FlipTriangle(triads, t, out int t2))
                {
                    flipped += 2;
                    idsFlipped.Add(t);
                    idsFlipped.Add(t2);
                }
            }

            return flipped;
        }
    }
}