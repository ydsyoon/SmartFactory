using System;

namespace SmartFactory.Twin.Core
{
    public sealed class HeatmapGrid
    {
        private readonly float[] cells;

        public HeatmapGrid(float width, float depth, float cellSize)
        {
            if (cellSize <= 0) throw new ArgumentOutOfRangeException(nameof(cellSize));
            CellSize = cellSize;
            Columns = Math.Max(1, (int)Math.Ceiling(width / cellSize));
            Rows = Math.Max(1, (int)Math.Ceiling(depth / cellSize));
            cells = new float[Columns * Rows];
        }

        public float CellSize { get; }
        public int Columns { get; }
        public int Rows { get; }
        public double HalfLifeSeconds { get; set; } = 120;
        public float Max { get; private set; }

        public float this[int column, int row] => cells[row * Columns + column];

        public bool Add(float x, float y, float weight)
        {
            int c = (int)Math.Floor(x / CellSize);
            int r = (int)Math.Floor(y / CellSize);
            if (c < 0 || r < 0 || c >= Columns || r >= Rows) return false;
            int i = r * Columns + c;
            cells[i] += weight;
            if (cells[i] > Max) Max = cells[i];
            return true;
        }

        public void Decay(double dt)
        {
            if (dt <= 0 || HalfLifeSeconds <= 0) return;
            float k = (float)Math.Pow(0.5, dt / HalfLifeSeconds);
            float max = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] *= k;
                if (cells[i] > max) max = cells[i];
            }
            Max = max;
        }

        public float Normalized(int column, int row) => Max <= 0 ? 0 : this[column, row] / Max;

        public void Clear()
        {
            Array.Clear(cells, 0, cells.Length);
            Max = 0;
        }

        public void Accumulate(TwinState state, double dt)
        {
            if (state == null || dt <= 0) return;
            foreach (var v in state.Vehicles.Values) Add(v.X, v.Y, (float)dt);
        }
    }
}