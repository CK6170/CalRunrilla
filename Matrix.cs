using System.Text;

namespace CalRunrilla
{
    internal class Matrix
    {
        public const double EPSILON = 1.0e-15;
        public static string matrixline = "------------------------------------------------------------------";
        public double[,]? Values { get; set; }
        public double Norm
        {
            get
            {
                if (Values == null)
                    return -1;
                return MatNorm(Values);
            }
        }
        public int Rows
        {
            get
            {
                if (Values == null)
                    return -1;
                return Values.GetLength(0);
            }
        }
        public int Cols
        {
            get
            {
                if (Values == null)
                    return -1;
                return Values.GetLength(1);
            }
        }
        public double this[int row, int col]
        {
            get
            {
                if (Values == null)
                    return double.MinValue;
                return Values[row, col];
            }
            set
            {
                if (Values != null)
                    Values[row, col] = value;
            }
        }
        public Matrix(double[,] matrix) { Values = matrix; }
        public Matrix(int rows, int cols) { Values = new double[rows, cols]; }
        public static Matrix operator -(Matrix matrix1, Matrix matrix2)
        {
            if (matrix1.Cols != matrix2.Cols || matrix1.Rows != matrix2.Rows)
                throw new Exception("Non-conformable matrices");

            Matrix result = new Matrix(matrix1.Rows, matrix1.Cols);

            for (int i = 0; i < matrix1.Rows; i++)
            {
                for (int j = 0; j < matrix1.Cols; j++)
                    result[i, j] = matrix1[i, j] - matrix2[i, j];
            }
            return result;
        }
        public static Matrix operator +(Matrix matrix1, Matrix matrix2)
        {
            if (matrix1.Cols != matrix2.Cols || matrix1.Rows != matrix2.Rows)
                throw new Exception("Non-conformable matrices");

            Matrix result = new Matrix(matrix1.Rows, matrix1.Cols);

            for (int i = 0; i < matrix1.Rows; i++)
            {
                for (int j = 0; j < matrix1.Cols; j++)
                    result[i, j] = matrix1[i, j] + matrix2[i, j];
            }
            return result;
        }
        public static Matrix operator *(Matrix matrix1, Matrix matrix2)
        {
            if (matrix1.Cols != matrix2.Rows)
                throw new Exception("Non-conformable matrices");

            Matrix result = new Matrix(matrix1.Rows, matrix2.Cols);

            for (int i = 0; i < matrix1.Rows; i++)
            {
                for (int j = 0; j < matrix2.Cols; j++)
                {
                    for (int k = 0; k < matrix1.Cols; k++)
                        result[i, j] += matrix1[i, k] * matrix2[k, j];
                }
            }
            return result;
        }
        public static Vector operator *(Matrix matrix, Vector vector)
        {
            if (matrix.Cols != vector.Length)
                throw new Exception("non-comform in MatVecProd");

            Vector result = new Vector(matrix.Rows);
            for (int i = 0; i < matrix.Rows; i++)
                for (int k = 0; k < matrix.Cols; k++)
                    result[i] += matrix[i, k] * vector[k];

            return result;
        }
        public static Vector operator *(Vector vector, Matrix matrix)
        {
            if (matrix.Rows != vector.Length)
                throw new Exception("non-comform in MatVecProd");

            Vector result = new Vector(matrix.Cols);
            for (int j = 0; j < matrix.Cols; j++)
                for (int k = 0; k < vector.Length; k++)
                    result[j] += vector[k] * matrix[k, j];

            return result;
        }
        public static bool operator ==(Matrix? matrix1, Matrix? matrix2)
        {
            return matrix1.Equals(matrix2);
        }
        public static bool operator !=(Matrix? matrix1, Matrix? matrix2)
        {
            return !matrix1.Equals(matrix2);
        }
        public override bool Equals(object? obj)
        {
            if (obj == null)
                return false;

            var mat = (Matrix)obj;

            if (mat.Rows != this.Rows || mat.Cols != this.Cols)
                return false;

            for (int i = 0; i < mat.Rows; i++)
            {
                for (int j = 0; j < mat.Cols; j++)
                {
                    if (Math.Abs(mat[i, j] - this[i, j]) > EPSILON)
                        return false;
                }
            }
            return true;
        }
        public string? ToString(string? title, string? format)
        {
            if (Values == null)
                return null;

            if (format == null)
                format = "";

            StringBuilder sb = new StringBuilder();
            int pad = Padding(format);
            sb.AppendLine(matrixline);
            sb.AppendLine(title);

            for (int i = 0; i < Rows; i++)
            {
                if (Rows <= 13)
                {
                    for (int j = 0; j < Cols; j++)
                    {
                        if (Cols <= 8)
                            sb.Append(Values[i, j].ToString(format).PadLeft(pad));
                        else
                        {
                            if (j == 5)
                                sb.Append("  ..");
                            else if (!(j > 5 && j < Cols - 2))
                                sb.Append(Values[i, j].ToString(format).PadLeft(pad));
                        }
                    }
                    sb.AppendLine();
                }
                else
                {
                    if (i == 8)
                    {
                        for (int j = 0; j < Cols; j++)
                        {
                            if (Cols <= 8)
                                sb.Append(" ..".PadLeft(pad));
                            else
                            {
                                if (j == 5)
                                    sb.Append("  ..");
                                else if (!(j > 5 && j < Cols - 2))
                                    sb.Append(" ..".PadLeft(pad));
                            }
                        }
                        sb.AppendLine();
                    }
                    else if (!(i > 8 && i < Rows - 4))
                    {
                        for (int j = 0; j < Cols; j++)
                        {
                            if (Cols <= 8)
                                sb.Append(Values[i, j].ToString(format).PadLeft(pad));
                            else
                            {
                                if (j == 5)
                                    sb.Append("  ..");
                                else if (!(j > 5 && j < Cols - 2))
                                    sb.Append(Values[i, j].ToString(format).PadLeft(pad));
                            }
                        }
                        sb.AppendLine();
                    }
                }
            }
            sb.Append(matrixline);
            return sb.ToString();
        }
        public (string? Text, string? Debug) ToStrings(string? title, string? format)
        {
            if (Values == null)
                return (string.Empty, string.Empty);

            if (format == null)
                format = "";

            StringBuilder sbT = new StringBuilder();
            StringBuilder sbD = new StringBuilder();
            int pad = Padding(format);

            sbT.AppendLine(matrixline);
            sbT.AppendLine(title);
            sbD.AppendLine(title);

            for (int i = 0; i < Rows; i++)
            {
                if (Rows <= 13)
                {
                    for (int j = 0; j < Cols; j++)
                    {
                        if (Cols <= 8)
                            sbT.Append(Values[i, j].ToString(format).PadLeft(pad));
                        else
                        {
                            if (j == 5)
                                sbT.Append("  ..");
                            else if (!(j > 5 && j < Cols - 2))
                                sbT.Append(Values[i, j].ToString(format).PadLeft(pad));
                        }
                    }
                    sbT.AppendLine();
                }
                else
                {
                    if (i == 8)
                    {
                        for (int j = 0; j < Cols; j++)
                        {
                            if (Cols <= 8)
                                sbT.Append(" ..".PadLeft(pad));
                            else
                            {
                                if (j == 5)
                                    sbT.Append("  ..");
                                else if (!(j > 5 && j < Cols - 2))
                                    sbT.Append(" ..".PadLeft(pad));
                            }
                        }
                        sbT.AppendLine();
                    }
                    else if (!(i > 8 && i < Rows - 4))
                    {
                        for (int j = 0; j < Cols; j++)
                        {
                            if (Cols <= 8)
                                sbT.Append(Values[i, j].ToString(format).PadLeft(pad));
                            else
                            {
                                if (j == 5)
                                    sbT.Append("  ..");
                                else if (!(j > 5 && j < Cols - 2))
                                    sbT.Append($"{Values[i, j].ToString(format)}".PadLeft(pad));
                            }
                        }
                        sbT.AppendLine();
                    }
                }
                for (int j = 0; j < Cols; j++)
                {
                    sbD.Append(Values[i, j]);
                    sbD.Append(",");
                }
                sbD.AppendLine();
            }
            sbT.Append(matrixline);
            return (sbT.ToString(), sbD.ToString());
        }
        public static int Padding(string format)
        {
            int pad;
            switch (format[0])
            {
                case 'E':
                    pad = int.Parse(format.Substring(1));
                    pad += 10;
                    break;
                case 'F':
                    pad = int.Parse(format.Substring(1));
                    pad += 5;
                    break;
                case 'X':
                    pad = int.Parse(format.Substring(1));
                    pad += 2;
                    break;
                default:
                    pad = format.Length + 1;
                    break;
            }
            return pad;
        }
        public Matrix InverseSVD()
        {
            return InverseSVD(this);
        }
        public static Matrix InverseSVD(Matrix matrix)
        {
            // SVD Jacobi algorithm
            // A = U * S * Vh
            // inv(A) = tr(Vh) * inv(S) * tr(U)
            (Matrix U, Matrix Vh, Vector s) = DecomposeSVD(matrix);//, out U, out Vh, out s);
            return Transpose(Vh) * (MatInvFromVec(s) * Transpose(U));
        }
        private static (Matrix U, Matrix Vh, Vector s) DecomposeSVD(Matrix mat)
        {
            Matrix A = Copy(mat); // working U
            Vector t = CalcErrors(A);// new Vector(cols);  // working s
            (Matrix Q, int ct) = Decompose(A, t);
            A = GetU(A, t);
            /*
            if (ct > 0)
            {
                throw new Exception("Jacobi iterations did not converge");
            }
            */
            return (A, Transpose(Q), t);
        }
        private static Vector CalcErrors(Matrix A)
        {
            Vector t = new Vector(A.Cols);  // working s
            // save the column error estimates
            for (int j = 0; j < A.Cols; j++)
            {
                Vector? cj = A.GetColumn(j);
                if (cj == null)
                    throw new Exception("Can't Calculate Errors");

                double sj = cj.Norm;
                t[j] = EPSILON * sj;
            }
            return t;
        }
        private static (Matrix Q, int counter) Decompose(Matrix A, Vector t)
        {
            int rows = A.Rows;
            int cols = A.Cols;
            Matrix Q = Identity(cols);
            int ct = 1;  // rotation counter
            int pass = 0;
            double tol = 10 * cols * EPSILON; // heuristic

            int passMax = 5 * cols;
            if (passMax < 15)
                passMax = 15; // heuristic

            while (ct > 0 && pass <= passMax)
            {
                ct = cols * (cols - 1) / 2;  // rotation counter
                for (int j = 0; j < cols - 1; j++)
                {
                    for (int k = j + 1; k < cols; k++)
                    {
                        (double a, double b, double p) = CalcTolerances(A, j, k);
                        // compute rotation angles
                        (double sin, double cos, bool sorted) = Angle(a, b, p);

                        if (sorted &&
                            ((Math.Abs(p) <= tol * (a * b)) || (a < t[j]) || (b < t[k])))
                        {
                            ct--;
                            continue;
                        }
                        // apply rotation to A (U)
                        A.Rotate(j, k, sin, cos);
                        // update singular values
                        t.Rotate(j, k, sin, cos);
                        // apply rotation to Q (V)
                        Q.Rotate(j, k, sin, cos);
                    }
                } 
                pass++;
            } 
            return (Q, ct);
        }
        private static Matrix GetU(Matrix A, Vector t)
        {
            int rows = A.Rows;
            int cols = A.Cols;
            double tol = 10 * cols * EPSILON; // heuristic
            double prevNorm = -1.0;
            for (int j = 0; j < cols; j++)
            {
                Vector? column = A.GetColumn(j);
                if (column == null)
                    throw new Exception("Can't Calculate Matrix U");

                double norm = column.Norm;

                // check if singular value is zero
                if (norm == 0.0 || prevNorm == 0.0 || (j > 0 && norm <= tol * prevNorm))
                {
                    t[j] = 0.0;
                    for (int i = 0; i < rows; i++)
                        A[i, j] = 0.0;
                    prevNorm = 0.0;
                }
                else
                {
                    t[j] = norm;
                    for (int i = 0; i < rows; i++)
                        A[i, j] = A[i, j] * 1.0 / norm;
                    prevNorm = norm;
                }
            }
            return A;
        }
        private static Matrix Rotate(Matrix mat, int j, int k, double sin, double cos)
        {
            for (int i = 0; i < mat.Rows; i++)
            {
                double Mij = mat[i, j];
                double Mik = mat[i, k];
                mat[i, j] = Mij * cos + Mik * sin;
                mat[i, k] = -Mij * sin + Mik * cos;
            }
            return mat;
        }
        private Matrix Rotate(int j, int k, double sin, double cos)
        {
            return Rotate(this, j, k, sin, cos);
        }
        private static (double a, double b, double p) CalcTolerances(Matrix mat, int j, int k)
        {
            Vector? cj = mat.GetColumn(j);
            Vector? ck = mat.GetColumn(k);

            if (cj == null || ck == null)
                throw new Exception("Can't Calculate Tolerances");

            double p = 2.0 * (cj * ck);
            double a = cj.Norm;
            double b = ck.Norm;

            return (a, b, p);
        }
        private static (double sin, double cos, bool sorted) Angle(double a, double b, double p)
        {
            double q = a * a - b * b;
            double v = Hypot(p, q);
            bool sorted = (a >= b);
            double sin, cos;
            if (v == 0 || sorted == false)
            {
                cos = 0.0;
                sin = 1.0;
            }
            else
            {
                cos = Math.Sqrt((v + q) / (2.0 * v));
                sin = p / (2.0 * v * cos);
            }
            return (sin, cos, sorted);
        }
        private static Matrix Identity(int n)
        {
            Matrix result = new Matrix(n, n);
            for (int i = 0; i < n; i++)
                result[i, i] = 1.0;
            return result;
        }
        public Vector? GetColumn(int j)
        {
            if (Values == null)
                return null;

            Vector result = new Vector(Rows);
            for (int i = 0; i < Rows; i++)
                result[i] = Values[i, j];
            return result;
        }
        public Vector? GetRow(int j)
        {
            if (Values == null)
                return null;

            Vector result = new Vector(Cols);
            for (int i = 0; i < Cols; i++)
                result[i] = Values[j, i];
            return result;
        }
        public Matrix? SetColumn(int j, double[] vector)
        {
            if (Values == null)
                return null;

            for (int i = 0; i < Rows; i++)
                Values[i, j] = vector[i];
            return this;
        }
        public Matrix? SetColumn(int j, Vector? vector)
        {
            if (vector == null || vector.Values == null)
                return null;
            return SetColumn(j, vector.Values);
        }
        public Matrix? SetRow(int j, double[] vector)
        {
            if (Values == null)
                return null;

            for (int i = 0; i < Cols; i++)
                Values[j, i] = vector[i];
            return this;
        }
        public Matrix? SetRow(int j, Vector? vector)
        {
            if (vector == null || vector.Values == null)
                return null;
            return SetRow(j, vector.Values);
        }
        private static Matrix Transpose(Matrix matrix)
        {
            int rows = matrix.Rows;
            int cols = matrix.Cols;

            Matrix result = new Matrix(cols, rows);
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                    result[j, i] = matrix[i, j];
            return result;
        }
        private static double Hypot(double x, double y)
        {
            return Math.Sqrt(x * x + y * y);
        }
        private static Matrix MatInvFromVec(Vector vec)
        {
            // Sinv from s
            int n = vec.Length;
            Matrix result = new Matrix(n, n);
            for (int i = 0; i < n; i++)
                result[i, i] = 1.0 / vec[i];
            return result;
        }
        private static double MatNorm(double[,] matrix)
        {
            int n = matrix.GetLength(0);
            int m = matrix.GetLength(1);
            double sum = 0.0;

            for (int i = 0; i < n; i++)
                for (int j = 0; j < m; j++)
                    sum += Math.Pow(matrix[i, j], 2);

            return Math.Sqrt(sum);
        }
        private static Matrix Copy(Matrix mat)
        {
            int rows = mat.Rows;
            int cols = mat.Cols;

            Matrix result = new Matrix(rows, cols);
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                    result[i, j] = mat[i, j];
            return result;
        }
        public Matrix InverseJG()
        {
            return InverseJG(this, Rows);
        }
        public static Matrix InverseJG(Matrix matrix, int order)
        {

            // Matrix Declaration.
            double temp;
            Matrix mat = new Matrix(order, 2*order);

            for (int i = 0; i < matrix.Rows; i++)
                for (int j = 0; j < matrix.Cols; j++)
                    mat[i, j] = matrix[i, j];
          
            for (int i = 0; i < order; i++)
            {

                // Create the Augmented Matrix 
                for (int j = 0; j < 2 * order; j++)
                {

                    // Add '1' at the diagonal places of
                    // the matrix to create a identity matrix
                    if (j == (i + order))
                        mat[i,j] = 1;
                }
            }
            // Interchange the row of matrix,
            // interchanging of row will start from the last row
            for (int i = order - 1; i > 0; i--)
            {

                if (mat[i - 1,0] < mat[i,0])
                {
                    Vector tempArr = mat.GetRow(i);
                    mat.SetRow(i, mat.GetRow(i - 1));
                    mat.SetRow(i - 1, tempArr);
                }
            }
            // Replace a row by sum of itself and a
            for (int i = 0; i < order; i++)
            {

                for (int j = 0; j < order; j++)
                {

                    if (j != i)
                    {

                        temp = mat[j, i] / mat[i, i];
                        for (int k = 0; k < 2 * order; k++)
                        {

                            mat[j, k] -= mat[i, k] * temp;
                        }
                    }
                }
            }
            for (int i = 0; i < order; i++)
            {

                temp = mat[i,i];
                for (int j = 0; j < 2 * order; j++)
                {

                    mat[i,j] = mat[i,j] / temp;
                }
            }
            Matrix mat1 = new Matrix(order,order);

            for (int i = 0; i < mat.Rows; i++)
                for (int j = 0; j < mat.Cols-order; j++)
                    mat1[i, j] = mat[i, j+order];

            return mat1;
        }

        public override int GetHashCode()
        {
            return 0;
        }
    }
}

/*
 * 
        private static (Matrix U, Matrix Vh, Vector s) DecomposeSVD(Matrix mat)
        {
            // assumes source matrix is square
            double EPSILON = 1.0e-15;

            Matrix A = Copy(mat); // working U
            int m = A.Rows;
            int n = A.Cols;  // check m == n
            Matrix Q = Identity(n); // working V
            Vector t = new Vector(n);  // working s

            int ct = 1;  // rotation counter
            int pass = 0;
            double tol = 10 * n * EPSILON; // heuristic

            int passMax = 5 * n;
            if (passMax < 15) 
                passMax = 15; // heuristic

            // save the column error estimates
            for (int j = 0; j < n; j++)
            {
                Vector cj = A.GetColumn(j);
                double sj = cj.Norm;
                t.Vector[j] = EPSILON * sj;
            }
            while (ct > 0 && pass <= passMax)
            {
                ct = n * (n - 1) / 2;  // rotation counter
                for (int j = 0; j < n - 1; j++)
                {
                    for (int k = j + 1; k < n; k++)
                    {
                        double sin; 
                        double cos;

                        Vector cj = A.GetColumn(j);
                        Vector ck = A.GetColumn(k);

                        double p = 2.0 * (cj* ck);
                        double a = cj.Norm;
                        double b = ck.Norm;

                        double q = a * a - b * b;
                        double v = Hypot(p, q);

                        double errorA = t.Vector[j];
                        double errorB = t.Vector[k];

                        bool sorted = (a >= b);
                        //if (a >= b) sorted = true;

                        bool orthog = (Math.Abs(p) <= tol * (a * b));
                        //if (Math.Abs(p) <= tol * (a * b)) orthog = true;

                        bool badA = (a < errorA);
                        //if (a < errorA) badA = true;
                        bool badB = (b < errorB);
                        //if (b < errorB) badB = true;

                        if (sorted == true && (orthog == true ||
                          badA == true || badB == true))
                        {
                            --ct;
                            continue;
                        }
                        // compute rotation angles
                        if (v == 0 || sorted == false)
                        {
                            cos = 0.0;
                            sin = 1.0;
                        }
                        else
                        {
                            cos = Math.Sqrt((v + q) / (2.0 * v));
                            sin = p / (2.0 * v * cos);
                        }
                        // apply rotation to A (U)
                        for (int i = 0; i < m; i++)
                        {
                            double Aik = A[i,k];
                            double Aij = A[i, j];
                            A[i, j] = Aij * cos + Aik * sin;
                            A[i, k] = -Aij * sin + Aik * cos;
                        }
                        // update singular values
                        t.Vector[j] = Math.Abs(cos) * errorA +
                          Math.Abs(sin) * errorB;
                        t.Vector[k] = Math.Abs(sin) * errorA +
                          Math.Abs(cos) * errorB;

                        // apply rotation to Q (V)
                        for (int i = 0; i < n; i++)
                        {
                            double Qij = Q[i, j];
                            double Qik = Q[i, k];
                            Q[i, j] = Qij * cos + Qik * sin;
                            Q[i, k] = -Qij * sin + Qik * cos;
                        } // i
                    } // k
                } // j

                ++pass;
            } // while
              //  compute singular values
            double prevNorm = -1.0;
            for (int j = 0; j < n; j++)
            {
                Vector column = A.GetColumn(j);
                double norm = column.Norm;

                // check if singular value is zero
                if (norm == 0.0 || prevNorm == 0.0
                  || (j > 0 && norm <= tol * prevNorm))
                {
                    t.Vector[j] = 0.0;
                    for (int i = 0; i < m; i++)
                        A[i, j] = 0.0;
                    prevNorm = 0.0;
                }
                else
                {
                    t.Vector[j] = norm;
                    for (int i = 0; i < m; i++)
                        A[i, j] = A[i, j] * 1.0 / norm;
                    prevNorm = norm;
                }
            }

            if (ct > 0)
            {
                throw new Exception("Jacobi iterations did not converge");
            }
            
return (A, Transpose(Q), t);
            // to sync with default np.linalg.svd() shapes:
            // if m < n, extract 1st m columns of U
            //   extract 1st m values of s
            //   extract 1st m rows of Vh
            // not applicable for matrix inverse.

            // if (m < n)
            // {
            //   U = MatExtractFirstColumns(U, m);
            //   s = VecExtractFirst(s, m);
            //   Vh = MatExtractFirstRows(Vh, m);
            // }

        } // MatDecomposeSVD
        */