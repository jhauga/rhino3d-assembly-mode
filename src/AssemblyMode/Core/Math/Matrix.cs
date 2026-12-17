using System;

namespace AssemblyMode.Core.Math
{
  /// <summary>
  /// A dense matrix of doubles in row-major order, with the two factorizations the
  /// solver needs: Cholesky for symmetric positive definite systems and the cyclic
  /// Jacobi method for the eigenvalues of a symmetric matrix.
  /// </summary>
  public sealed class Matrix
  {
    readonly double[] _data;

    public Matrix(int rows, int columns)
    {
      if (rows < 0) throw new ArgumentOutOfRangeException(nameof(rows));
      if (columns < 0) throw new ArgumentOutOfRangeException(nameof(columns));
      Rows = rows;
      Columns = columns;
      _data = new double[rows * columns];
    }

    public int Rows { get; }

    public int Columns { get; }

    public double this[int row, int column]
    {
      get { return _data[row * Columns + column]; }
      set { _data[row * Columns + column] = value; }
    }

    /// <summary>A matrix from rows of equal length.</summary>
    public static Matrix FromRows(params double[][] rows)
    {
      if (rows == null) throw new ArgumentNullException(nameof(rows));
      int columns = rows.Length == 0 ? 0 : rows[0].Length;
      var matrix = new Matrix(rows.Length, columns);
      for (int r = 0; r < rows.Length; r++)
      {
        if (rows[r].Length != columns)
          throw new ArgumentException("Every row needs the same length.", nameof(rows));
        for (int c = 0; c < columns; c++)
          matrix[r, c] = rows[r][c];
      }
      return matrix;
    }

    public static Matrix Identity(int size)
    {
      var matrix = new Matrix(size, size);
      for (int i = 0; i < size; i++)
        matrix[i, i] = 1.0;
      return matrix;
    }

    public Matrix Clone()
    {
      var copy = new Matrix(Rows, Columns);
      Array.Copy(_data, copy._data, _data.Length);
      return copy;
    }

    public Matrix Transpose()
    {
      var result = new Matrix(Columns, Rows);
      for (int r = 0; r < Rows; r++)
        for (int c = 0; c < Columns; c++)
          result[c, r] = this[r, c];
      return result;
    }

    public Matrix Multiply(Matrix other)
    {
      if (other == null) throw new ArgumentNullException(nameof(other));
      if (Columns != other.Rows)
        throw new ArgumentException("The sizes do not fit.", nameof(other));

      var result = new Matrix(Rows, other.Columns);
      for (int r = 0; r < Rows; r++)
      {
        for (int k = 0; k < Columns; k++)
        {
          double value = this[r, k];
          if (value == 0.0)
            continue;
          for (int c = 0; c < other.Columns; c++)
            result[r, c] += value * other[k, c];
        }
      }
      return result;
    }

    /// <summary>This matrix times a column vector.</summary>
    public double[] Multiply(double[] vector)
    {
      if (vector == null) throw new ArgumentNullException(nameof(vector));
      if (vector.Length != Columns)
        throw new ArgumentException("The vector needs one number per column.", nameof(vector));

      var result = new double[Rows];
      for (int r = 0; r < Rows; r++)
      {
        double sum = 0.0;
        for (int c = 0; c < Columns; c++)
          sum += this[r, c] * vector[c];
        result[r] = sum;
      }
      return result;
    }

    /// <summary>The transpose of this matrix times a column vector.</summary>
    public double[] TransposeMultiply(double[] vector)
    {
      if (vector == null) throw new ArgumentNullException(nameof(vector));
      if (vector.Length != Rows)
        throw new ArgumentException("The vector needs one number per row.", nameof(vector));

      var result = new double[Columns];
      for (int r = 0; r < Rows; r++)
      {
        double value = vector[r];
        if (value == 0.0)
          continue;
        for (int c = 0; c < Columns; c++)
          result[c] += this[r, c] * value;
      }
      return result;
    }

    /// <summary>The transpose of this matrix times this matrix: symmetric, one row and column per column here.</summary>
    public Matrix Gram()
    {
      var result = new Matrix(Columns, Columns);
      for (int r = 0; r < Rows; r++)
      {
        for (int i = 0; i < Columns; i++)
        {
          double value = this[r, i];
          if (value == 0.0)
            continue;
          for (int j = i; j < Columns; j++)
            result[i, j] += value * this[r, j];
        }
      }
      for (int i = 0; i < Columns; i++)
        for (int j = 0; j < i; j++)
          result[i, j] = result[j, i];
      return result;
    }

    /// <summary>The largest absolute entry.</summary>
    public double MaxAbs()
    {
      double max = 0.0;
      for (int i = 0; i < _data.Length; i++)
      {
        double value = System.Math.Abs(_data[i]);
        if (value > max)
          max = value;
      }
      return max;
    }

    // ---- Cholesky ---------------------------------------------------------------

    /// <summary>
    /// Factors a symmetric positive definite matrix as L times its transpose, L lower
    /// triangular. Returns false, with no factor, when the matrix is not positive
    /// definite. Only the lower triangle of <paramref name="a"/> is read.
    /// </summary>
    public static bool TryCholesky(Matrix a, out Matrix lower)
    {
      if (a == null) throw new ArgumentNullException(nameof(a));
      if (a.Rows != a.Columns)
        throw new ArgumentException("The matrix must be square.", nameof(a));

      int n = a.Rows;
      var l = new Matrix(n, n);
      for (int j = 0; j < n; j++)
      {
        double diagonal = a[j, j];
        for (int k = 0; k < j; k++)
          diagonal -= l[j, k] * l[j, k];
        if (!(diagonal > 0.0) || double.IsInfinity(diagonal))
        {
          lower = null;
          return false;
        }
        double root = System.Math.Sqrt(diagonal);
        l[j, j] = root;

        for (int i = j + 1; i < n; i++)
        {
          double sum = a[i, j];
          for (int k = 0; k < j; k++)
            sum -= l[i, k] * l[j, k];
          l[i, j] = sum / root;
        }
      }
      lower = l;
      return true;
    }

    /// <summary>Solves L L^T x = b for x, given the factor from <see cref="TryCholesky"/>.</summary>
    public static double[] SolveWithCholesky(Matrix lower, double[] b)
    {
      if (lower == null) throw new ArgumentNullException(nameof(lower));
      if (b == null) throw new ArgumentNullException(nameof(b));
      int n = lower.Rows;
      if (b.Length != n)
        throw new ArgumentException("The right-hand side needs one number per row.", nameof(b));

      var y = new double[n];
      for (int i = 0; i < n; i++)
      {
        double sum = b[i];
        for (int k = 0; k < i; k++)
          sum -= lower[i, k] * y[k];
        y[i] = sum / lower[i, i];
      }

      var x = new double[n];
      for (int i = n - 1; i >= 0; i--)
      {
        double sum = y[i];
        for (int k = i + 1; k < n; k++)
          sum -= lower[k, i] * x[k];
        x[i] = sum / lower[i, i];
      }
      return x;
    }

    /// <summary>
    /// Solves A x = b for a symmetric positive definite A. Returns false when A is not
    /// positive definite.
    /// </summary>
    public static bool TrySolveCholesky(Matrix a, double[] b, out double[] x)
    {
      if (!TryCholesky(a, out Matrix lower))
      {
        x = null;
        return false;
      }
      x = SolveWithCholesky(lower, b);
      return true;
    }

    // ---- Symmetric Jacobi -------------------------------------------------------

    /// <summary>
    /// The eigenvalues and eigenvectors of a symmetric matrix by the cyclic Jacobi
    /// method. The values come back largest first; column i of
    /// <paramref name="vectors"/> is the unit eigenvector of <c>values[i]</c>. Only the
    /// upper triangle of <paramref name="symmetric"/> is read.
    /// </summary>
    public static void JacobiEigen(Matrix symmetric, out double[] values, out Matrix vectors, int maxSweeps = 100)
    {
      if (symmetric == null) throw new ArgumentNullException(nameof(symmetric));
      if (symmetric.Rows != symmetric.Columns)
        throw new ArgumentException("The matrix must be square.", nameof(symmetric));

      int n = symmetric.Rows;
      // Plain arrays: the inner loops below run n cubed times a sweep.
      var a = new double[n * n];
      var v = new double[n * n];
      for (int i = 0; i < n; i++)
      {
        v[i * n + i] = 1.0;
        for (int j = i; j < n; j++)
        {
          double value = symmetric[i, j];
          a[i * n + j] = value;
          a[j * n + i] = value;
        }
      }

      for (int sweep = 0; sweep < maxSweeps; sweep++)
      {
        double off = 0.0;
        double all = 0.0;
        for (int i = 0; i < n; i++)
        {
          all += a[i * n + i] * a[i * n + i];
          for (int j = i + 1; j < n; j++)
          {
            double value = a[i * n + j];
            off += value * value;
            all += 2.0 * value * value;
          }
        }
        if (off == 0.0 || off <= 1e-30 * all)
          break;

        for (int p = 0; p < n - 1; p++)
        {
          int rowP = p * n;
          for (int q = p + 1; q < n; q++)
          {
            int rowQ = q * n;
            double apq = a[rowP + q];
            if (apq == 0.0)
              continue;

            double theta = (a[rowQ + q] - a[rowP + p]) / (2.0 * apq);
            double t = theta >= 0.0
              ? 1.0 / (theta + System.Math.Sqrt(theta * theta + 1.0))
              : -1.0 / (-theta + System.Math.Sqrt(theta * theta + 1.0));
            double c = 1.0 / System.Math.Sqrt(t * t + 1.0);
            double s = t * c;

            a[rowP + p] -= t * apq;
            a[rowQ + q] += t * apq;
            a[rowP + q] = 0.0;
            a[rowQ + p] = 0.0;

            for (int k = 0; k < n; k++)
            {
              int rowK = k * n;
              if (k != p && k != q)
              {
                double akp = a[rowK + p];
                double akq = a[rowK + q];
                double newKp = c * akp - s * akq;
                double newKq = s * akp + c * akq;
                a[rowK + p] = newKp;
                a[rowP + k] = newKp;
                a[rowK + q] = newKq;
                a[rowQ + k] = newKq;
              }

              double vkp = v[rowK + p];
              double vkq = v[rowK + q];
              v[rowK + p] = c * vkp - s * vkq;
              v[rowK + q] = s * vkp + c * vkq;
            }
          }
        }
      }

      // Largest first, the vectors following their values.
      var order = new int[n];
      for (int i = 0; i < n; i++)
        order[i] = i;
      var diagonal = new double[n];
      for (int i = 0; i < n; i++)
        diagonal[i] = a[i * n + i];
      Array.Sort(order, (x, y) =>
      {
        int byValue = diagonal[y].CompareTo(diagonal[x]);
        return byValue != 0 ? byValue : x.CompareTo(y);
      });

      values = new double[n];
      vectors = new Matrix(n, n);
      for (int i = 0; i < n; i++)
      {
        values[i] = diagonal[order[i]];
        for (int k = 0; k < n; k++)
          vectors[k, i] = v[k * n + order[i]];
      }
    }
  }
}
