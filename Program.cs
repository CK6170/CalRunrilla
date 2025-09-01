using System;
using System.IO.Ports;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using static System.Net.Mime.MediaTypeNames;
using String = System.String;
using Style = PrettyText.STYLE;
using PTConsole = PrettyText.Console;
using LEO485 = Sentinel.Leo485;
using System.Xml;
using Sentinel;

namespace CalRunrilla
{
    class Program
    {
        [DllImport("kernel32.dll", ExactSpelling = true)]
        static extern IntPtr GetConsoleWindow();

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetConsoleFont(IntPtr hWnd, uint index);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr GetStdHandle(int nStdHandle);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        const int HIDE = 0;
        const int MAXIMIZE = 3;
        const int MINIMIZE = 6;
        const int RESTORE = 9;

        const int MAXLCS = 4;

        const int WIDTH = 21;
        const int SHIFT = 14;
        const int SHIFTINDEX = 6;
        const bool DEMO = false;

        enum LMR { LEFT = 0, MIDDLE, RIGHT }
        enum FB { FRONT = 0, BACK }
        enum BAY { FIRST = 0, SECOND, THIRD, FOURTH, FIFTH, SIXTH, SEVENTH, EIGHTH }

        static string calibmsg = "\nPut {0} on the {1} Bay on the {2} side in the {3} of the Shelf and Press 'C' to continue. Or <ESC> to exit.";
        static string zeromsg = "\nClear the Bay(s) and Press 'C' to continue. Or <ESC> to exit.";
        static string matrixline = Matrix.matrixline;

        static int BarsPerRow;
        static void Main(string[] args)
        {
            // Console Setup
            try
            {
                //Full Screen
                IntPtr ThisConsole = GetConsoleWindow();
                ShowWindow(ThisConsole, MAXIMIZE);
                if (Console.BackgroundColor == ConsoleColor.Black)
                {
                    Console.Title = $"Calibrate Runrilla Version: " +
                        $"              {Assembly.GetExecutingAssembly().GetName().Version}";
                    Console.BackgroundColor = ConsoleColor.Black;
                    Console.Clear();
                    Console.CursorVisible = false;
                }
            }
            catch { /* That My Window!!!*/ }
            do
            {
                Console.Clear();
                BarsPerRow = CalcBarsPerRow(Console.WindowWidth);
                CalRunrilla(args[0]);
            }
            while (Next("\n\n\nPress 'R' to Retry, <ESC> to exit", ConsoleKey.R))
                         ;
        }
        static void CalRunrilla(string args0)
        {
            string json = File.ReadAllText(args0);
            PARAMETERS? parameters = new PARAMETERS();
            LEO485 Bars = new LEO485();
            try
            {               
                parameters = JsonSerializer.Deserialize<PARAMETERS>(json);

                if (parameters == null || parameters.BARS == null)
                    throw new Exception("Json file error");
             //   PTConsole.PrintJson(parameters, true, true);
            }
            catch (Exception e)
            {
                PTConsole.WriteLine("\n\n" + e.Message, Style.ERROR);
                return;
            }
            try
            {   
                if (parameters.BARS.Count == 0)
                {
                    throw new Exception("No Bars defined");
                }
                // Setup Bars communication
                Bars = new LEO485(parameters.SERIAL, parameters.BARS);
                Bars.Open();

                if (!CheckVersion(Bars))
                    PTConsole.WriteLine($"Trying to continue...", Style.MESSAGE);


                // Zero Calibration
                Matrix AD0 = ZeroCalibration(Bars, parameters);
                // Weight Calibration
                Matrix ADV = WeightCalibration(Bars, parameters);
                // Calculate factors
                StringBuilder debug = CalcZerosFactors(ADV, AD0, parameters);
                // Add to debug file
                if (parameters.DEBUG)
                {
                    string res = DateTime.Now.ToString().Replace(" ", ",") + debug.ToString();
                    Save2Debug(args0.Replace(".json", "_debug.csv"), res, parameters);
                }
                if (Next("Do you want to flash the bars and save the parameters file? (Y/N)", ConsoleKey.Y, ConsoleKey.N))
                {
                    Save2JSON(args0.Replace(".json", "_calibrated.json"), parameters);
                    FlashParameters(Bars, parameters);
                }
                Bars.Close();
            }
            catch (Exception e)
            {
                PTConsole.WriteLine($"{Spacing(parameters.BARS.Count)}{e.Message}", Style.ERROR);
                Bars.Close();
            }
        }
        static bool Next(string message, ConsoleKey next, ConsoleKey exit = ConsoleKey.Escape)
        {
            while (Console.KeyAvailable == true)
                Console.ReadKey(true);

            ConsoleColor c = Console.ForegroundColor;
            PTConsole.WriteLine(message, Style.MESSAGE);
            
            do
            {
                ConsoleKey key = Console.ReadKey(true).Key;
                if (key == next)
                    return true;
                if (key == exit)
                    return false;
            }
            while (Console.KeyAvailable == false)
                                ;
            return false;
        }
        static Matrix ZeroCalibration(LEO485 Bars, PARAMETERS parameters)
        {
            if (!ShowADC(Bars, zeromsg, parameters.AUTO))
                throw new Exception("\nThe process has been cancelled.");

            long[] ADs = Averaging(Bars, parameters);
            return UpdateMatrix(ADs, 3 * (parameters.BARS.Count - 1), Bars.nLCs);
        }
        static Matrix WeightCalibration(LEO485 Bars, PARAMETERS parameters)
        {
            int nlcs = Bars.nLCs;
            int nbars = Bars.Count;
            int nloads = 3 * (nbars - 1) * nlcs;
            nbars *= nlcs;
            Matrix ADV = new Matrix(nloads, nbars);
            // Weights Calibration
            for (int j = 0; j < nloads; j++)
            {
                ADV = WeightCalibration(Bars, parameters, ADV, j);
            }
            return ADV;
        }
        static Matrix WeightCalibration(LEO485 Bars, PARAMETERS parameters,
            Matrix ADV, int index)
        {
            StringBuilder sb = new StringBuilder(calibmsg);
            sb.Replace("{0}", $"{parameters.WEIGHT}");
            sb.Replace("{1}", $"{(BAY)(index / 6)}");
            sb.Replace("{2}", $"{(LMR)((index / 2) % 3)}");
            sb.Replace("{3}", $"{(FB)(index % 2)}");
          
            if (!ShowADC(Bars, sb.ToString(), parameters.AUTO))
                throw new Exception("\nThe process has been cancelled.");

            //Get Weights
            long[] ADs = Averaging(Bars, parameters);
            return UpdateMatrix(ADV, ADs, index, Bars.nLCs);
        }
        static void IndexTitle(int num, LEO485 bars)
        {
            try
            {
                int nlcs = bars.nLCs;
                int cursor = Console.CursorTop;
                int left, top; 
                for (int i = 0; i < num; i++)
                {
                    left = (i % BarsPerRow) * WIDTH + SHIFTINDEX;
                    top = cursor + (i / BarsPerRow) * (nlcs + 1);

                    if (top < Console.BufferHeight)
                        PTConsole.Write($"({i + 1:00}):", Style.INDEX1, left, top);
             
                    int k = 0;
                    for (int j = 0; j < MAXLCS; j++)
                    {
                        if ((bars.Bars[i].LCS & (1 << j)) != 0)
                        {
                            int writeTop = top + k++;
                            if (writeTop < Console.BufferHeight)
                                PTConsole.Write($"[{j + 1}]", Style.INDEX2, left + 5, writeTop);
                        }
                    }
                }
                Console.CursorTop = cursor;
            }
            catch { throw; }
        }
        private static long[] ADUpdate(LEO485 bars, long[] ADs)
        {
            int lcs = bars.nLCs;
            int cursor = Console.CursorTop;
            for (int j = 0; j < bars.Count; j++)
            {
                try
                {
                    ulong[] bruts = GetBruts(bars, j);
                    ShowBruts(bruts, j, cursor, Style.AVGING);

                    for (int i = 0; i < lcs; i++)
                        ADs[j * lcs + i] += (long)bruts[i];
                }
                catch { }
            }
            Console.CursorTop = cursor;
            return ADs;
        }
        private static void ADIgnore(LEO485 bars)
        {
            int lcs = bars.nLCs;
            int cursor = Console.CursorTop;
            for (int j = 0; j < bars.Count; j++)
            {
                try
                {
                    ulong[] bruts = GetBruts(bars, j);
                    ShowBruts(bruts, j, cursor, Style.DEBUG);
                }
                catch { }
            }
            Console.CursorTop = cursor;
        }
        private static long[] Averaging(LEO485 bars, PARAMETERS parameters)
        {
            long[] ADs = new long[bars.Count * bars.nLCs];
            int l = 0;
            int cursor = Console.CursorTop;
            // Summing
            while (l++ < parameters.AVG)
            {
                try
                {
                    PTConsole.Write($"[{l:0000}]", Style.DEBUG, 0, cursor);
                    ADIgnore(bars);
                }
                catch { }
            }
            l = 0;
            while (l++ < parameters.AVG)
            {
                try
                {
                    PTConsole.Write($"[{l:0000}]", Style.AVGING, 0, cursor);
                    ADs = ADUpdate(bars, ADs);
                }
                catch { }
            }
            Console.CursorTop = cursor;

            for (int j = 0; j < bars.Count * bars.nLCs; j++)
                ADs[j] = (long)(ADs[j] / parameters.AVG + 0.5);

            return ADs;
        }
        private static Matrix UpdateMatrix(long[] ADs, int calibs, int nlcs)
        {
            int nbars = ADs.Length;
            Vector AD = new Vector(nbars);
            
            PTConsole.Write("[Zero]", Style.AVG, 0, -1);
            int cursor = Console.CursorTop;
            nbars /= nlcs;

            int curr, left, top;
            for (int j = 0; j < nbars; j++)
            {
                for (int i = 0; i < nlcs; i++)
                {
                    curr = j * nlcs + i;
                    left = (j % BarsPerRow) * WIDTH + SHIFT;
                    top = cursor + i + (j / BarsPerRow) * (nlcs + 1);
                    if (top < Console.BufferHeight)
                        PTConsole.Write($"{ADs[curr]:0000000000}", Style.AVG, left,top);
                    AD[curr] = ADs[curr];
                }
            }
            int newCursorTop = cursor + (nlcs + 1) * (1 + (nbars - 1) / BarsPerRow);
            if (newCursorTop < Console.BufferHeight)
                Console.CursorTop = newCursorTop;

            Matrix AD0 = new Matrix(calibs * nlcs, nbars * nlcs);

            for (int i = 0; i < calibs * nlcs; i++)
            {
                AD0.SetRow(i, AD);
            }
            return AD0;
        }
        private static Matrix UpdateMatrix(Matrix ADC, long[] ADs, int index, int nlcs)
        {
            int nbars = ADs.Length;
            PTConsole.Write($"[{index + 1:0000}]", Style.AVG, 0, -1);
            int cursor = Console.CursorTop;
            nbars /= nlcs;
            int curr, left, top;

            for (int j = 0; j < nbars; j++)
            {
                for (int i = 0; i < nlcs; i++)
                {
                    curr = j * nlcs + i;
                    left = (j % BarsPerRow) * WIDTH + SHIFT;
                    top = cursor + i + (j / BarsPerRow) * (nlcs + 1);
                    if (top < Console.BufferHeight)
                        PTConsole.Write($"{ADs[curr]:0000000000}", Style.AVG, left, top);
                    ADC[index, curr] = ADs[curr];
                }
            }
            int newCursorTop = cursor + (nlcs + 1) * (1 + (nbars - 1) / BarsPerRow);
            if (newCursorTop < Console.BufferHeight)
                Console.CursorTop = newCursorTop;
            return ADC;
        }
        private static bool ShowADC(LEO485 bars, string message, bool auto = false,
            ConsoleKey next = ConsoleKey.C, ConsoleKey exit = ConsoleKey.Escape)
        {
            int n = bars.Count;
            while (Console.KeyAvailable == true)
                Console.ReadKey(true);

            PTConsole.WriteLine($"\n{message}", Style.MESSAGE);
            PTConsole.Write("[Live]",Style.LIVE,0, -1);
            IndexTitle(n, bars);

            int j = 0;
            int cursor = Console.CursorTop;
            bool ret = false;

            while (true)
            {
                if (Console.KeyAvailable == true)
                {
                    ConsoleKey key = Console.ReadKey(true).Key;

                    if (key == next)
                    {
                        ret = true;
                        break;
                    }
                    if (key == exit)
                    {
                        ret = false;
                        break;
                    }
                }
                ulong[] bruts = GetBruts(bars, j);
                ShowBruts(bruts, j, cursor);

                if (++j == n)
                {
                    if (auto)
                    {
                        ret = true;
                        break;
                    }
                    j = 0;
                }
            }
            Console.CursorTop = cursor;
            return ret;
        }
        static private ulong[] GetBruts(LEO485 bars, int barindex)
        {
            //List<(int ID, ulong brut)> bruts = new List<(int ID, ulong brut)>();

            ulong[] bruts = new ulong[bars.nLCs];
            int tries = 10;
            while (--tries > 0)
            {
                if (DEMO)
                {
                    bruts = DemoBruts(bruts);
                    break;
                }
                if (bars.GetADs(barindex, out bruts))
                    break;
            }
            if (tries == 0)
            {
                bars.Reboot(barindex);
                //   throw new Exception("No Response from Bars!");
            }
            return bruts;//.Select(c => c.brut).ToList().ToArray();
        }
        static private void ShowBruts(ulong[] bruts, int barindex, int position, Style style = Style.LIVE)
        {
            int nlcs = bruts.Length;
            int left = (barindex % BarsPerRow) * WIDTH + SHIFT;
            int top = position + (barindex / BarsPerRow) * (nlcs + 1);
            for (int i = 0; i < bruts.Length; i++)
            {
                int writeTop = top + i;
                if (writeTop < Console.BufferHeight)
                    PTConsole.Write($"{bruts[i]:0000000000}", style, left, writeTop);
            }
        }
        private static StringBuilder CalcZerosFactors(Matrix ADV, Matrix AD0, PARAMETERS parameters)
        {
            Vector? factors;
            Vector? Zeros;
            IEEE754? ieee;
            StringBuilder debug = new StringBuilder("\n");

            try
            {
                // Calculations              
                Matrix ADD = ADV - AD0;
                Vector W = new Vector(ADV.Rows, parameters.WEIGHT);
                Matrix ADI = ADD.InverseSVD();

                if (parameters.DEBUG == true)
                {
                    RecordData(Style.DEBUG, debug, AD0, "AD0", "#########0");
                    RecordData(Style.DEBUG, debug, ADV, "ADV", "#########0");
                    RecordData(Style.DEBUG, debug, ADD, "ADV-AD0", "#########0");
                    RecordData(Style.DEBUG, debug, W, "W", "#####0.0");
                    RecordData(Style.DEBUG, debug, ADI, "ADI", "E4");
                }
                factors = ADI * W;
                if (factors == null || factors.Values == null)
                    throw new Exception("Factors' Calculation Error");

                Zeros = AD0.GetRow(0);

                RecordData(Style.RESULTS, debug, Zeros, "Zeros", "#########0");
                RecordData(Style.RESULTS, debug, factors, "factors", "F19");
                ieee = new IEEE754(factors.Values);

                RecordData(Style.RESULTS, debug, ieee, "IEEE-754");

                if (parameters.DEBUG == true)
                {
                    Vector check = ADD * factors;
                    RecordData(Style.DEBUG, debug, check, "Check", "#####0.0");
                    PTConsole.WriteLine(matrixline, Style.DEBUG);
                    double norm = (check - W).Norm / parameters.WEIGHT;
                    
                    PTConsole.WriteLine($"Error: {norm:E3}", Style.DEBUG);
                    debug.AppendLine($"Error,{norm:E3}");
                    PTConsole.WriteLine(matrixline, Style.DEBUG);

                    PTConsole.WriteLine($"Non-Linearity: {ADI.Norm:E3}", Style.DEBUG);
                    debug.AppendLine($"Non-Linearity,{ADI.Norm:E3}");
                    PTConsole.WriteLine(matrixline, Style.DEBUG );
                    debug.AppendLine(matrixline);
                }
                int nbars = parameters.BARS.Count;
                int nlcs = Zeros.Length / nbars;

                for (int i = 0; i < nbars; i++)
                {
                    parameters.BARS[i].LC = new List<Sentinel.LC>();
                    for (int j = 0; j < nlcs; j++)
                    {
                        int index = i * nlcs + j;
                        Sentinel.LC lc = new Sentinel.LC();
                        lc.ZERO = (ulong)Zeros[index];
                        lc.FACTOR = (float)factors[index];
                        lc.IEEE = $"{ieee[index]:X8}";
                        parameters.BARS[i].LC.Add(lc);
                    }
                }
            }
            catch { throw; }
            return debug;
        }
        private static void RecordData(Style style,
            StringBuilder dstring, Matrix? matrix, string? title, string? format)
        {
            if (matrix == null)
                return;
            (string? text, string? debug) = matrix.ToStrings(title, format);
            if (text == null)
                text = String.Empty;
            PTConsole.WriteLine(text, style);
            dstring.AppendLine(debug);
        }
        private static void RecordData(Style style,
            StringBuilder dstring, Vector? vector, string? title, string? format)
        {
            if (vector == null)
                return;
            (string? text, string? debug) = vector.ToStrings(title, format);
            if (text == null)
                text = String.Empty;
            PTConsole.WriteLine(text, style);
            dstring.AppendLine(debug);
        }
        private static void RecordData(Style style, StringBuilder dstring, IEEE754? ieee, string? title)
        {
            if (ieee == null)
                return;
            (string? text, string? debug) = ieee.ToStrings(title);
            if (text == null)
                text = String.Empty;
            PTConsole.WriteLine(text, style);
            dstring.AppendLine(debug);
        }
        private static void Save2JSON(string file, PARAMETERS? parameters)
        {
            if (parameters == null)
                return;
            try
            {
                SENTINEL? sentinel = new SENTINEL();

                sentinel.SERIAL = parameters.SERIAL;
                sentinel.BARS = parameters.BARS;

                if (!parameters.RESULTAPP.ToLower().Contains("notepad++"))
                    ProcessFile.KillProcess(parameters.RESULTAPP, file);

                string json = JsonSerializer.Serialize<SENTINEL>(sentinel,
                                new JsonSerializerOptions() { WriteIndented = true });

                PTConsole.PrintJson<SENTINEL>(json, true, true);
                File.WriteAllText(file, json);
                PTConsole.WriteLine(Environment.NewLine + file + " Saved", Style.MESSAGE);
                
                if (parameters.OPEN && OperatingSystem.IsWindows())
                    ProcessFile.RunFile(parameters.RESULTAPP, file);
            }
            catch { throw; }
        } private static void FlashParameters(LEO485 bars, PARAMETERS? parameters)
        {
            if (parameters == null || parameters.BARS == null || parameters.BARS[0].LC == null)
                return;
            try
            {
                int nbars = parameters.BARS.Count;
                int nlcs = parameters.BARS[0].LC.Count; 
                if (!bars.OpenToUpdate())
                    throw new Exception(" Cannot enter to parameters' update mode\n");

                for (int i = 0; i < nbars; i++)
                {
                    PTConsole.WriteLine($"\nBAR({i+1})", Style.INDEX1);
                    PTConsole.WriteLine($" ID={parameters.BARS[i].ID}", Style.INDEX1);
                    string lcs = ActiveLCs(parameters.BARS[i]).ToString();
                    PTConsole.WriteLine($" LCS={lcs}", Style.INDEX1);
                    bool flashed = true;
                    Vector? zero = new Vector(nlcs);
                    Vector? facs = new Vector(nlcs);
                    double zeravg = 0;
                    for (int j = 0; j < nlcs; j++)
                    {
                        zero[j] = parameters.BARS[i].LC[j].ZERO; 
                        facs[j] = parameters.BARS[i].LC[j].FACTOR;
                        zeravg += zero[j] * facs[j];
                    }
                    if (zeravg < 0)
                    {
                        zeravg = 0;
                        PTConsole.WriteLine("Avg. Zero reference is negative", Style.WARNING);
                    }
                    PTConsole.WriteLine(" Flashing Zeros:", Style.MESSAGE);
                    if (!(flashed &= bars.WriteZeros(i, zero.Values, (ulong)(zeravg / nlcs + 0.5))))
                        PTConsole.WriteLine(" Cannot flash Zeros to Bar", Style.ERROR);

                    PTConsole.WriteLine(" Flashing factors:", Style.MESSAGE);
                    if (!(flashed &= bars.WriteFactors(i, facs.Values)))
                        PTConsole.WriteLine(" Cannot flash Factors to Bar", Style.ERROR);

                    if (!bars.Reboot(i))
                        PTConsole.WriteLine(" Cannot reboots Bar", Style.WARNING);
                    
                    if (flashed)
                        PTConsole.WriteLine(" Flashed!", Style.MESSAGE);
                    else
                        PTConsole.WriteLine(" Couldn't be flashed", Style.ERROR);
                }
            }
            catch { throw; }
        }
       
        private static void Save2Debug(string file, string results, 
                                                            PARAMETERS parameters)
        {
            try
            {
                ProcessFile.KillProcess(parameters.DEBUGAPP, file);
                string content = String.Empty;
                if (File.Exists(file))
                {
                    content = File.ReadAllText(file);
                }
                File.WriteAllText(file, results + content);
                if (parameters.OPEN && OperatingSystem.IsWindows())
                    ProcessFile.RunFile(parameters.DEBUGAPP, file);
            }
            catch { throw; }
        }
        private static bool CheckVersion(LEO485 Bars)
        {
            int err = 0;
            for (int i = 0; i < Bars.Count; i++)
            {
                (int ID, int major, int minor) = Bars.GetVersion(i);
                if (ID != 12009)
                    throw new Exception($"Wrong Version ID ({ID}) in Bar[{i + 1}]");
                if (major != 1)
                    throw new Exception($"Wrong Version major build ({major}) in Bar[{i + 1}]");
                if (minor != 202)
                {
                    PTConsole.WriteLine($"Wrong Version minor build ({minor}) in Bar[{i + 1}]", Style.WARNING);
                    err++;
                }
            }
            return (err == 0);
        }
        private static uint ActiveLCs(Sentinel.BAR bar)
        {
            uint n = 0;

            for (int i = 0; i < MAXLCS; i++)
            {
                if ((bar.LCS & (1 << i)) != 0)
                {
                    n *= 10;
                    n += (uint)(i + 1);
                }
            }
            return n;
        }
        private static ulong[] DemoBruts(ulong[] bruts)
        {
            Random random = new Random();
            for (int i = 0; i < bruts.Length; i++)
                bruts[i] = (ulong)random.NextInt64(150000000, 150030000);

            return bruts;
        }
        private static int CalcBarsPerRow(int width)
        {
            double e = width / 22.8;
            return (int)(e - 0.45);
        }
        private static string Spacing(int nbars)
        {
            nbars--;
            nbars /= BarsPerRow;
            nbars++;
            nbars *= 2;
            string spaces = "\n";
            for (int i = 0; i <= nbars; i++)
                spaces += "\n";

            return spaces;
        }
        internal static double[][] ToJaggedArray(double[,] twoDimensionalArray)
        {
            int rowsFirstIndex = twoDimensionalArray.GetLowerBound(0);
            int rowsLastIndex = twoDimensionalArray.GetUpperBound(0);
            int numberOfRows = rowsLastIndex - rowsFirstIndex + 1;

            int columnsFirstIndex = twoDimensionalArray.GetLowerBound(1);
            int columnsLastIndex = twoDimensionalArray.GetUpperBound(1);
            int numberOfColumns = columnsLastIndex - columnsFirstIndex + 1;

            double[][] jaggedArray = new double[numberOfRows][];
            for (int i = 0; i < numberOfRows; i++)
            {
                jaggedArray[i] = new double[numberOfColumns];

                for (int j = 0; j < numberOfColumns; j++)
                {
                    jaggedArray[i][j] = twoDimensionalArray[i + rowsFirstIndex, j + columnsFirstIndex];
                }
            }
            return jaggedArray;
        }
        internal static double[,] To2DArray(double[][] source)
        {
            try
            {
                int FirstDim = source.Length;
                int SecondDim = source.GroupBy(row => row.Length).Single().Key; // throws InvalidOperationException if source is not rectangular

                var result = new double[FirstDim, SecondDim];
                for (int i = 0; i < FirstDim; ++i)
                    for (int j = 0; j < SecondDim; ++j)
                        result[i, j] = source[i][j];

                return result;
            }
            catch (InvalidOperationException)
            {
                throw new InvalidOperationException("The given jagged array is not rectangular.");
            }
        }
    }
    internal class PARAMETERS
    {
        public Sentinel.SERIAL? SERIAL {  get; set; }
        public int WEIGHT { get; set; }
        public int AVG { get; set; }
        public bool DEBUG { get; set; }
        public bool OPEN { get; set; }
        public bool AUTO { get; set; }
        public string? RESULTAPP { get; set; }
        public string? DEBUGAPP { get; set; }
        public List<Sentinel.BAR>? BARS { get; set; }
    }
    internal class SENTINEL
    {
        public Sentinel.SERIAL? SERIAL { get; set; }
        public List<Sentinel.BAR>? BARS { get; set; }
    }
}