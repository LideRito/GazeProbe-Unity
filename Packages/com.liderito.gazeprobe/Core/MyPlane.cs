namespace GazeProbe
{
    // A rows x cols grid of doubles, one per pixel: a colour channel or any map derived from one.
    public sealed class MyPlane
    {
        public readonly int Rows;
        public readonly int Cols;
        public readonly double[] V;

        public MyPlane(int rows, int cols, double fill = 0.0)
        {
            Rows = rows;
            Cols = cols;
            V = new double[rows * cols];
            if (fill != 0.0)
                System.Array.Fill(V, fill);
        }

        public int Size => V.Length;

        // A class is shared by reference, so a snapshot has to be an explicit copy.
        public MyPlane Clone()
        {
            var copy = new MyPlane(Rows, Cols);
            System.Array.Copy(V, copy.V, V.Length);
            return copy;
        }

        // Row-major with row 0 at the top of the picture, the same layout as the C++ version.
        public double this[int r, int c]
        {
            get => V[r * Cols + c];
            set => V[r * Cols + c] = value;
        }
    }
}
