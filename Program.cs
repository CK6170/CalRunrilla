using System;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Style = PrettyText.STYLE;
using PTConsole = PrettyText.Console;
using LEO485 = Sentinel.Leo485;
using Sentinel;

namespace CalRunrilla
{
    class Program
    {
        const int MAXLCS = 4;
        const int WIDTH = 21;
        const int SHIFT = 14;
        const int SHIFTINDEX = 6;

        enum LMR { LEFT = 0, MIDDLE, RIGHT }
        enum FB { FRONT = 0, BACK }
        enum BAY { FIRST = 0, SECOND, THIRD, FOURTH, FIFTH, SIXTH, SEVENTH, EIGHTH }

        static string calibmsg = "\nPut {0} on the {1} Bay on the {2} side in the {3} of the Shelf and Press 'C' to continue. Or <ESC> to exit.";
        static string zeromsg = "\nClear the Bay(s) and Press 'C' to continue. Or <ESC> to exit.";
        static string matrixline = Matrix.matrixline;
        static int BarsPerRow;

        static void Main(string[] args)
        {
            try
            {
                if (Console.BackgroundColor == ConsoleColor.Black)
                {
                    Console.Title = $"Calibrate Runrilla Version: {Assembly.GetExecutingAssembly().GetName().Version}";
                    Console.BackgroundColor = ConsoleColor.Black;
                    Console.Clear();
                    Console.CursorVisible = false;
                }
            }
            catch { /* ignore console host specifics */ }

            do
            {
                Console.Clear();
                BarsPerRow = CalcBarsPerRow(Console.WindowWidth);
                CalRunrilla(args[0]);
            }
            while (Next("\n\n\nPress 'R' to Retry, <ESC> to exit", ConsoleKey.R));
        }

        static void CalRunrilla(string args0)
        {
            BarsPerRow = CalcBarsPerRow(Console.WindowWidth);

            string json = File.ReadAllText(args0);
            PARAMETERS? parameters;
            LEO485 Bars = new LEO485();

            try
            {
                parameters = JsonSerializer.Deserialize<PARAMETERS>(json);
                if (parameters == null || parameters.BARS == null)
                    throw new Exception("Json file error");
            }
            catch (Exception e)
            {
                PTConsole.WriteLine("\n\n" + e.Message, Style.ERROR);
                return;
            }

            try
            {
                if (parameters.BARS.Count == 0)
                    throw new Exception("No Bars defined");

                Bars = new LEO485(parameters.SERIAL, parameters.BARS);
                Bars.Open();

                if (!CheckVersion(Bars, parameters))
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
                    Save2Debug(args0.Replace(".json", "_debug.csv"), res);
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

            PTConsole.WriteLine(message, Style.MESSAGE);

            do
            {
                ConsoleKey key = Console.ReadKey(true).Key;
                if (key == next) return true;
                if (key == exit) return false;
            }
            while (!Console.KeyAvailable);

            return false;
        }

        static Matrix ZeroCalibration(LEO485 Bars, PARAMETERS parameters)
        {
            if (!ShowADC(Bars, zeromsg))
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

            if (!ShowADC(Bars, sb.ToString()))
                throw new Exception("\nThe process has been cancelled.");

            // Get Weights
            long[] ADs = Averaging(Bars, parameters);
            return UpdateMatrix(ADV, ADs, index, Bars.nLCs);
        }
        static void IndexTitle(LEO485 bars)
        {
            try
            {
                int nlcs = bars.nLCs;
                int num = bars.Count;
                int cursor = Console.CursorTop;
                int maxTop = Math.Max(0, Console.BufferHeight - 1);
                int left, top;
                for (int i = 0; i < num; i++)
                {
                    left = (i % BarsPerRow) * WIDTH + SHIFTINDEX;
                    top = cursor + (i / BarsPerRow) * (nlcs + 1);

                    if (top > maxTop) top = maxTop;
                    if (top < 0) top = 0;

                    // Title line for the bar
                    PTConsole.Write($"({i + 1:00}):", Style.INDEX1, left, top);

                    // LC labels should appear UNDER the title; offset by +1
                    int k = 0;
                    for (int j = 0; j < MAXLCS; j++)
                    {
                        if ((bars.Bars[i].LCS & (1 << j)) != 0)
                        {
                            int writeTop = top + k++;
                            if (writeTop > maxTop) writeTop = maxTop;
                            if (writeTop < 0) writeTop = 0;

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
                    ShowBruts(bars, bruts, j, cursor, Style.AVGING);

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
                    ShowBruts(bars, bruts, j, cursor, Style.DEBUG);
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
                        PTConsole.Write($"{ADs[curr]:0000000000}", Style.AVG, left, top);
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
        // Restore the previous "compute entire grid" ShowADC implementation.
        private static bool ShowADC(LEO485 bars, string message, ConsoleKey next = ConsoleKey.C, ConsoleKey exit = ConsoleKey.Escape)
        {
            while (Console.KeyAvailable)
                Console.ReadKey(true);

            BarsPerRow = CalcBarsPerRow(Console.BufferWidth);

            Console.CursorTop--;
            PTConsole.WriteLine($"{message}", Style.MESSAGE);
            PTConsole.Write("[Live]", Style.LIVE, 0, -1);

            IndexTitle(bars);
            return ManipulateADC(bars, next, exit);
        }
        private static bool ManipulateADC(LEO485 bars, ConsoleKey next = ConsoleKey.C, ConsoleKey exit = ConsoleKey.Escape)
        {
            int cursorTop = Console.CursorTop;
            int j = 0;
            bool ret = false;

            while (true)
            {
                if (Console.KeyAvailable)
                {
                    var key = Console.ReadKey(true).Key;
                    if (key == next) { ret = true; break; }
                    if (key == exit) { ret = false; break; }
                }

                ulong[] bruts = GetBruts(bars, j);
                ShowBruts(bars, bruts, j, cursorTop);

                if (++j == bars.Count)
                {
                    j = 0;
                }
            }

            Console.CursorTop = cursorTop;
            return ret;
        }
        static private ulong[] GetBruts(LEO485 bars, int barindex)
        {
            ulong[] bruts = new ulong[bars.nLCs];
            int tries = 10;
            while (--tries > 0)
            {
                if (bars.GetADs(barindex, out bruts))
                    break;
            }
            if (tries == 0)
            {
                bars.Reboot(barindex);
            }
            return bruts;
        }
        // Replaced ShowBruts: map bruts to the same active-LC layout IndexTitle uses.
        static private void ShowBruts(LEO485 bars, ulong[] bruts, int barindex, int position, Style style = Style.LIVE)
        {
            int nlcs = bars.nLCs; // total LC slots per bar (layout spacing)
            int left = (barindex % BarsPerRow) * WIDTH + SHIFT;
            int top = position + (barindex / BarsPerRow) * (nlcs + 1);

            int maxTop = Math.Max(0, Console.BufferHeight - 1);

            int k = 0; // visual row index for active LCs
            for (int lcBit = 0; lcBit < MAXLCS; lcBit++)
            {
                if ((bars.Bars[barindex].LCS & (1 << lcBit)) != 0)
                {
                    // Data rows should be under the title -> offset by +1
                    int writeTop = top + k;
                    if (writeTop > maxTop) writeTop = maxTop;
                    if (writeTop < 0) writeTop = 0;

                    ulong value = (lcBit < bruts.Length) ? bruts[lcBit] : 0UL;
                    PTConsole.Write($"{value:0000000000}", style, left, writeTop);
                    k++;
                }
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
                    PTConsole.WriteLine(matrixline, Style.DEBUG);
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

                string json = JsonSerializer.Serialize<SENTINEL>(sentinel,
                                new JsonSerializerOptions() { WriteIndented = true });

                PTConsole.PrintJson<SENTINEL>(json, true, true);
                File.WriteAllText(file, json);
                PTConsole.WriteLine(Environment.NewLine + file + " Saved", Style.MESSAGE);
            }
            catch { throw; }
        }

        private static void Save2Debug(string file, string results)
        {
            try
            {
                string content = String.Empty;
                if (File.Exists(file))
                {
                    content = File.ReadAllText(file);
                }
                File.WriteAllText(file, results + content);
            }
            catch { throw; }
        }
        private static void FlashParameters(LEO485 bars, PARAMETERS? parameters)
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
                    PTConsole.WriteLine($"\nBAR({i + 1})", Style.INDEX1);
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

        private static bool CheckVersion(LEO485 Bars, PARAMETERS? parameters)
        {
            // Defaults (previous hardcoded values)
            int expectedId = 12009;
            int expectedMajor = 1;
            int expectedMinor = 202;

            // Try to read expected values from parameters.VERSION (preferred) or parameters.SERIAL (fallback).
            try
            {
                if (parameters != null)
                {
                    if (parameters.VERSION != null)
                    {
                        if (parameters.VERSION.ID != 0) expectedId = parameters.VERSION.ID;
                        if (parameters.VERSION.MAJOR != 0) expectedMajor = parameters.VERSION.MAJOR;
                        if (parameters.VERSION.MINOR != 0) expectedMinor = parameters.VERSION.MINOR;
                    }
                    else if (parameters.SERIAL != null)
                    {
                        var s = parameters.SERIAL;
                        Type sType = s.GetType();
                        object? val;

                        // ID
                        val = sType.GetProperty("ID", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)?.GetValue(s)
                              ?? sType.GetProperty("Id", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)?.GetValue(s);
                        if (val != null && int.TryParse(val.ToString(), out int idv))
                            expectedId = idv;

                        // MAJOR
                        val = sType.GetProperty("MAJOR", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)?.GetValue(s)
                              ?? sType.GetProperty("Major", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)?.GetValue(s);
                        if (val != null && int.TryParse(val.ToString(), out int majv))
                            expectedMajor = majv;

                        // MINOR (optional)
                        val = sType.GetProperty("MINOR", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)?.GetValue(s)
                              ?? sType.GetProperty("Minor", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)?.GetValue(s);
                        if (val != null && int.TryParse(val.ToString(), out int minv))
                            expectedMinor = minv;
                    }
                }
            }
            catch
            {
                // ignore and use defaults
            }

            int err = 0;
            for (int i = 0; i < Bars.Count; i++)
            {
                (int ID, int major, int minor) = Bars.GetVersion(i);
                if (ID != expectedId)
                    throw new Exception($"Wrong Version ID ({ID}) in Bar[{i + 1}] (expected {expectedId})");
                if (major != expectedMajor)
                    throw new Exception($"Wrong Version major build ({major}) in Bar[{i + 1}] (expected {expectedMajor})");
                if (minor != expectedMinor)
                {
                    PTConsole.WriteLine($"Wrong Version minor build ({minor}) in Bar[{i + 1}] (expected {expectedMinor})", Style.WARNING);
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
        private static int CalcBarsPerRow(int width)
        {
            if (width <= 0)
                return 1;

            // Original heuristic: e = width / 22.8 then subtract 0.45 before truncating.
            double e = width / 22.8;
            int bars = (int)(e - 0.45);

            // Ensure at least one bar per row and avoid negative results.
            return Math.Max(1, bars);
        }
        private static string Spacing(int nbars)
        {
            // Produce vertical spacing based on BarsPerRow (keeps original layout behaviour).
            nbars--;
            if (BarsPerRow <= 0) BarsPerRow = 1;
            nbars /= BarsPerRow;
            nbars++;
            nbars *= 2;
            string spaces = "\n";
            for (int i = 0; i <= nbars; i++)
                spaces += "\n";
            return spaces;
        }
    }
    internal class PARAMETERS
    {
        public Sentinel.SERIAL? SERIAL { get; set; }
        public VERSION? VERSION { get; set; }
        public int WEIGHT { get; set; }
        public int AVG { get; set; }
        public bool DEBUG { get; set; }
        public List<Sentinel.BAR>? BARS { get; set; }
    }

    internal class SENTINEL
    {
        public Sentinel.SERIAL? SERIAL { get; set; }
        public List<Sentinel.BAR>? BARS { get; set; }
    }

    internal class VERSION
    {
        public int ID { get; set; }
        public int MAJOR { get; set; }
        public int MINOR { get; set; }
    }

}