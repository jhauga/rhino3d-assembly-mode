using AssemblyMode.Core.Math;
using Xunit;

namespace AssemblyMode.Core.Tests
{
  public class MatrixTests
  {
    static Matrix Classic()
      => Matrix.FromRows(
        new[] { 4.0, 12.0, -16.0 },
        new[] { 12.0, 37.0, -43.0 },
        new[] { -16.0, -43.0, 98.0 });

    static void Near(Matrix expected, Matrix actual, double tolerance)
    {
      Assert.Equal(expected.Rows, actual.Rows);
      Assert.Equal(expected.Columns, actual.Columns);
      for (int r = 0; r < expected.Rows; r++)
        for (int c = 0; c < expected.Columns; c++)
          TestHelp.Near(expected[r, c], actual[r, c], tolerance);
    }

    [Fact]
    public void IdentityFromRowsAndClone()
    {
      Matrix identity = Matrix.Identity(3);
      Matrix rows = Matrix.FromRows(new[] { 1.0, 0.0, 0.0 }, new[] { 0.0, 1.0, 0.0 }, new[] { 0.0, 0.0, 1.0 });
      Near(rows, identity, 0.0);

      Matrix copy = identity.Clone();
      copy[0, 1] = 5.0;
      Assert.Equal(0.0, identity[0, 1]);
      Assert.Equal(5.0, copy[0, 1]);
    }

    [Fact]
    public void MultiplyAndTranspose()
    {
      Matrix a = Matrix.FromRows(new[] { 1.0, 2.0, 3.0 }, new[] { 4.0, 5.0, 6.0 });
      Matrix b = Matrix.FromRows(new[] { 7.0, 8.0 }, new[] { 9.0, 10.0 }, new[] { 11.0, 12.0 });

      Near(Matrix.FromRows(new[] { 58.0, 64.0 }, new[] { 139.0, 154.0 }), a.Multiply(b), 0.0);
      Near(Matrix.FromRows(new[] { 1.0, 4.0 }, new[] { 2.0, 5.0 }, new[] { 3.0, 6.0 }), a.Transpose(), 0.0);
      Assert.Equal(new[] { 14.0, 32.0 }, a.Multiply(new[] { 1.0, 2.0, 3.0 }));
      Assert.Equal(new[] { 9.0, 12.0, 15.0 }, a.TransposeMultiply(new[] { 1.0, 2.0 }));
      Assert.Equal(6.0, a.MaxAbs());
    }

    [Fact]
    public void GramIsTheTransposeTimesTheMatrix()
    {
      Matrix a = Matrix.FromRows(
        new[] { 1.0, 2.0, 0.0 },
        new[] { 0.0, -1.0, 3.0 },
        new[] { 4.0, 0.0, 0.5 },
        new[] { 2.0, 2.0, 2.0 });

      Near(a.Transpose().Multiply(a), a.Gram(), 1e-14);
    }

    [Fact]
    public void CholeskyGivesTheKnownFactor()
    {
      Matrix lower;

      Assert.True(Matrix.TryCholesky(Classic(), out lower));

      Near(Matrix.FromRows(new[] { 2.0, 0.0, 0.0 }, new[] { 6.0, 1.0, 0.0 }, new[] { -8.0, 5.0, 3.0 }), lower, 1e-14);
    }

    [Fact]
    public void CholeskySolvesTheSystem()
    {
      // Classic() times (1, 2, 3).
      double[] b = { -20.0, -43.0, 192.0 };
      double[] x;

      Assert.True(Matrix.TrySolveCholesky(Classic(), b, out x));

      TestHelp.Near(1.0, x[0], 1e-12);
      TestHelp.Near(2.0, x[1], 1e-12);
      TestHelp.Near(3.0, x[2], 1e-12);
    }

    [Fact]
    public void CholeskyRefusesAMatrixThatIsNotPositiveDefinite()
    {
      Matrix lower;
      double[] x;

      Assert.False(Matrix.TryCholesky(Matrix.FromRows(new[] { 1.0, 2.0 }, new[] { 2.0, 1.0 }), out lower));
      Assert.Null(lower);
      Assert.False(Matrix.TrySolveCholesky(new Matrix(2, 2), new[] { 1.0, 1.0 }, out x));
      Assert.Null(x);
    }

    [Fact]
    public void JacobiOnATwoByTwo()
    {
      double[] values;
      Matrix vectors;

      Matrix.JacobiEigen(Matrix.FromRows(new[] { 2.0, 1.0 }, new[] { 1.0, 2.0 }), out values, out vectors);

      TestHelp.Near(3.0, values[0], 1e-14);
      TestHelp.Near(1.0, values[1], 1e-14);
      double root = System.Math.Sqrt(0.5);
      TestHelp.Near(root, System.Math.Abs(vectors[0, 0]), 1e-14);
      TestHelp.Near(root, System.Math.Abs(vectors[1, 0]), 1e-14);
      // The first vector is along (1, 1) and the second along (1, -1).
      Assert.True(vectors[0, 0] * vectors[1, 0] > 0.0);
      Assert.True(vectors[0, 1] * vectors[1, 1] < 0.0);
    }

    [Fact]
    public void JacobiGivesTheKnownValuesLargestFirst()
    {
      Matrix a = Matrix.FromRows(new[] { 2.0, 0.0, 0.0 }, new[] { 0.0, 3.0, 4.0 }, new[] { 0.0, 4.0, 9.0 });
      double[] values;
      Matrix vectors;

      Matrix.JacobiEigen(a, out values, out vectors);

      TestHelp.Near(11.0, values[0], 1e-13);
      TestHelp.Near(2.0, values[1], 1e-13);
      TestHelp.Near(1.0, values[2], 1e-13);
      AssertEigenPairs(a, values, vectors, 1e-12);
    }

    [Fact]
    public void JacobiOnARankOneMatrixFindsTheZeros()
    {
      // (1, 2, 2) times its transpose: one eigenvalue of 9 and two of zero.
      Matrix a = Matrix.FromRows(new[] { 1.0, 2.0, 2.0 }, new[] { 2.0, 4.0, 4.0 }, new[] { 2.0, 4.0, 4.0 });
      double[] values;
      Matrix vectors;

      Matrix.JacobiEigen(a, out values, out vectors);

      TestHelp.Near(9.0, values[0], 1e-13);
      TestHelp.Near(0.0, values[1], 1e-13);
      TestHelp.Near(0.0, values[2], 1e-13);
      TestHelp.Near(1.0 / 3.0, System.Math.Abs(vectors[0, 0]), 1e-13);
      TestHelp.Near(2.0 / 3.0, System.Math.Abs(vectors[1, 0]), 1e-13);
      TestHelp.Near(2.0 / 3.0, System.Math.Abs(vectors[2, 0]), 1e-13);
    }

    [Fact]
    public void JacobiRebuildsALargerMatrix()
    {
      // A fixed symmetric 8 by 8 matrix.
      const int n = 8;
      var a = new Matrix(n, n);
      for (int i = 0; i < n; i++)
        for (int j = i; j < n; j++)
        {
          double value = System.Math.Sin(1.0 + 3.0 * i + 7.0 * j) + (i == j ? 2.0 + i : 0.0);
          a[i, j] = value;
          a[j, i] = value;
        }
      double[] values;
      Matrix vectors;

      Matrix.JacobiEigen(a, out values, out vectors);

      for (int i = 1; i < n; i++)
        Assert.True(values[i - 1] >= values[i]);
      AssertEigenPairs(a, values, vectors, 1e-11);

      var diagonal = new Matrix(n, n);
      for (int i = 0; i < n; i++)
        diagonal[i, i] = values[i];
      Near(a, vectors.Multiply(diagonal).Multiply(vectors.Transpose()), 1e-11);
    }

    static void AssertEigenPairs(Matrix a, double[] values, Matrix vectors, double tolerance)
    {
      int n = a.Rows;
      for (int i = 0; i < n; i++)
      {
        var v = new double[n];
        for (int k = 0; k < n; k++)
          v[k] = vectors[k, i];
        double[] av = a.Multiply(v);
        for (int k = 0; k < n; k++)
          TestHelp.Near(values[i] * v[k], av[k], tolerance);
      }
      Near(Matrix.Identity(n), vectors.Transpose().Multiply(vectors), tolerance);
    }
  }
}
