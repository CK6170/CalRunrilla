using System.Text;

namespace CalRunrilla
{
    internal class Vector
    {
        const double EPSILON = Matrix.EPSILON;
        static string matrixline = Matrix.matrixline;
        public double[]? Values { get; set; }
        public double Norm
        {
            get
            {
                if (Values == null)
                    return -1;
                return VecNorm(Values);
            }
        }
        public int Length
        {
            get
            {
                if (Values == null)
                    return -1;
                return Values.Length;
            }
        }
        public double this[int n]
        {
            get
            {
                if (Values == null)
                    return double.MinValue;
                return Values[n];
            }
            set
            {
                if (Values != null)
                    Values[n] = value;
            }
        }
        public Vector(double[] vector) { Values = vector; }
        public Vector(int n) { Values = new double[n]; }
        public Vector(int n, double val)
        {
            Values = new double[n];
            for (int i = 0; i < n; i++)
                Values[i] = val;
        }
        public static Vector operator -(Vector vector1, Vector vector2)
        {
            int n1 = vector1.Length;
            int n2 = vector2.Length; ;

            if (n1 != n2)
                throw new Exception("non-comform in VecSub");

            Vector result = new Vector(n1);

            for (int i = 0; i < n1; i++)
                result[i] = vector1[i] - vector2[i];

            return result;
        }
        public static double operator *(Vector vector1, Vector vector2)
        {
            int n = vector1.Length;
            double sum = 0.0;
            for (int i = 0; i < n; i++)
                sum += vector1[i] * vector2[i];
            return sum;
        }
        public static bool operator ==(Vector? vector1, Vector? vector2)
        {
            return vector1.Equals(vector2);
        }
        public static bool operator !=(Vector? vector1, Vector? vector2)
        {
            return !vector1.Equals(vector2);
        }
        public override bool Equals(object? obj)
        {
            if (obj == null)
                return false;

            var vec = (Vector)obj;

            if (vec.Length != this.Length)
                return false;

            for (int i = 0; i < vec.Length; i++)
            {
                if (Math.Abs(vec[i] - this[i]) > EPSILON)
                    return false;
            }
            return true;
        }
        public string? ToString(string? title, string? format)
        {
            if (Values == null)
                return string.Empty;

            if (format == null)
                format = "";

            StringBuilder sb = new StringBuilder();
            int pad = Matrix.Padding(format);

            sb.AppendLine(matrixline);
            sb.AppendLine(title);
            for (int i = 0; i < Length; i++)
            {
                if (i == 8)
                    sb.AppendLine(" ..".PadLeft(pad));
                else if (!(i > 8 && i < Length - 4))
                    sb.AppendLine(Values[i].ToString(format).PadLeft(pad));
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
            int pad = Matrix.Padding(format);

            sbT.AppendLine(matrixline);
            sbT.AppendLine(title);
            sbD.AppendLine(title);

            for (int i = 0; i < Length; i++)
            {
                if (Length <= 13)
                    sbT.AppendLine($"{Values[i].ToString(format)}".PadLeft(pad));
                else
                {
                    if (i == 8)
                        sbT.AppendLine(" ..".PadLeft(pad));
                    else if (!(i > 8 && i < Length - 4))
                        sbT.AppendLine($"{Values[i].ToString(format)}".PadLeft(pad));
                }
                sbD.Append(Values[i]);
                sbD.AppendLine();
            }
            sbT.Append(matrixline);
            return (sbT.ToString(), sbD.ToString());
        }
        public IEEE754? ToIEEE754()
        {
            if (Values == null)
                return null;
            IEEE754 ieee = new IEEE754(Values);
            return ieee;
        }
        public Vector Rotate(int j, int k, double sin, double cos)
        {
            return Rotate(this, j, k, sin, cos); ;
        }
        private static Vector Rotate(Vector vec, int j, int k, double sin, double cos)
        {
            vec[j] = Math.Abs(cos) * vec[j] + Math.Abs(sin) * vec[k];
            vec[k] = Math.Abs(sin) * vec[j] + Math.Abs(cos) * vec[k];
            return vec;
        }
        private static double VecNorm(double[] vec)
        {
            double sum = 0.0;
            int n = vec.Length;
            if (n == 0)
                throw new ArgumentException("Vector is null");

            for (int i = 0; i < n; i++)
                sum += Math.Pow(vec[i], 2);

            return Math.Sqrt(sum);
        }
        public override int GetHashCode()
        {
            return 0;
        }
    }
}
