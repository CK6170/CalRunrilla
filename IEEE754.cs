using System.Text;

namespace CalRunrilla
{
    internal class IEEE754
    {
        static string matrixline = Matrix.matrixline;
        public int[]? Values { get; set; }
        public int Length
        {
            get
            {
                if (Values == null)
                    return -1;
                return Values.Length;
            }
        }
        public int this[int n]
        {
            get
            {
                if (Values == null)
                    return int.MinValue;
                return Values[n];
            }
            set
            {
                if (Values != null)
                    Values[n] = value;
            }
        }
        public IEEE754(int[] ieee) { Values = ieee; }
        public IEEE754(int n) { Values = new int[n]; }
        public IEEE754(double[] values)
        {
            int n = values.Length;
            Values = new int[n];
            for (int i = 0; i < n; i++)
                Values[i] = ToIEEE754((float)values[i]);
        }
        public IEEE754(int n, int val)
        {
            Values = new int[n];
            for (int i = 0; i < n; i++)
                Values[i] = val;
        }
        private static int ToIEEE754(float f)
        {
            var bytes = BitConverter.GetBytes(f);
            return BitConverter.ToInt32(bytes, 0);
        }
        public string ToString(string? title, string? format)
        {
            if (Values == null)
                return string.Empty;

            if (format == null)
                format = "";

            StringBuilder sb = new StringBuilder();
            int pad = Matrix.Padding(format);

            sb.AppendLine(matrixline);
            sb.AppendLine(title);
            for (int i = 0; i < Values.Length; i++)
            {
                sb.AppendLine(Values[i].ToString(format).PadLeft(pad));
            }
            sb.AppendLine(matrixline);
            return sb.ToString();
        }
        public (string? Text, string? Debug) ToStrings(string? title)
        {
            if (Values == null)
                return (string.Empty, string.Empty);

            StringBuilder sbT = new StringBuilder();
            StringBuilder sbD = new StringBuilder();
            int pad = Matrix.Padding("X8");

            sbT.AppendLine(matrixline);
            sbT.AppendLine(title);
            sbD.AppendLine(title);

            for (int i = 0; i < Values.Length; i++)
            {
                if (Values.Length <= 13)
                    sbT.AppendLine(Values[i].ToString("X8").PadLeft(pad));
                else
                {
                    if (i == 8)
                        sbT.AppendLine(" ..".PadLeft(pad));
                    else if (!(i > 8 && i < Values.Length - 4))
                        sbT.AppendLine(Values[i].ToString("X8").PadLeft(pad));
                }
                sbD.AppendLine(Values[i].ToString("X8"));
            }
            sbT.Append(matrixline);
            return (sbT.ToString(), sbD.ToString());
        }
    }
}
