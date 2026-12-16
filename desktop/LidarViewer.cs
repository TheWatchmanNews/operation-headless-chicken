using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal sealed class FrameReader
{
    // Accept eight values with optional horizontal whitespace and a trailing comma.
    private static readonly Regex Row = new Regex(
        @"\A[ \t]*y([0-7])[ \t]*:[ \t]*([0-9]{1,5}(?:[ \t]*,[ \t]*[0-9]{1,5}){7})[ \t]*,?[ \t]*\z");
    private readonly StringBuilder line = new StringBuilder(80);
    private readonly int[] frame = new int[64];
    private int nextRow;
    private bool discardLine;

    public long BytesReceived { get; private set; }
    public long RowsAccepted { get; private set; }
    public long RowsRejected { get; private set; }
    public long FramesReceived { get; private set; }

    public void Push(byte[] chunk, int count, Action<int[]> completed)
    {
        BytesReceived += count;
        for (int index = 0; index < count; index++)
        {
            char character = (char)chunk[index];
            if (character == '\r' || character == '\n')
            {
                // With CRLF, the second delimiter finds an empty line.
                if (!discardLine && line.Length != 0) ReadRow(line.ToString(), completed);
                line.Clear();
                discardLine = false;
            }
            else if (!discardLine)
            {
                if (line.Length < 128) line.Append(character);
                else
                {
                    RowsRejected++;
                    nextRow = 0;
                    discardLine = true;
                }
            }
        }
    }

    private void ReadRow(string line, Action<int[]> completed)
    {
        if (String.IsNullOrWhiteSpace(line)) return;
        Match match = Row.Match(line);
        if (!match.Success)
        {
            RowsRejected++;
            nextRow = 0;
            return;
        }
        int row = match.Groups[1].Value[0] - '0';
        if (row == 0) nextRow = 0;
        if (row != nextRow)
        {
            RowsRejected++;
            nextRow = 0;
            return;
        }
        string[] values = match.Groups[2].Value.Split(',');
        for (int col = 0; col < 8; col++)
            frame[row * 8 + col] = int.Parse(values[col], CultureInfo.InvariantCulture);
        RowsAccepted++;
        nextRow = (row + 1) % 8;
        if (row == 7)
        {
            FramesReceived++;
            completed(frame);
        }
    }
}

public sealed class HeadPositionTracker
{
    private const int BackgroundFrames = 24;
    private const int NeutralFrames = 12;
    internal static readonly double HalfWidth = Math.Tan(Math.PI / 6);
    private readonly int[,] samples = new int[64, BackgroundFrames];
    private readonly double[] background = new double[64];
    private readonly double[] margin = new double[64];
    private readonly bool[] foreground = new bool[64];
    private readonly bool[] visited = new bool[64];
    private readonly int[] component = new int[64];
    private readonly int[] sorted = new int[BackgroundFrames];
    private int sampleCount;
    private int neutralCount;
    private int goodCount;
    private Position neutralSum;
    private Position neutral;
    private Position lastMeasured;
    private Position displayed;
    private bool hasPosition;
    private double lastUpdate;

    public string Calibration { get; private set; }
    public string State { get; private set; }
    public double Confidence { get; private set; }
    public double? X { get { return hasPosition ? (double?)(displayed.X - neutral.X) : null; } }
    public double? Y { get { return hasPosition ? (double?)(displayed.Y - neutral.Y) : null; } }
    public double? Z { get { return hasPosition ? (double?)(neutral.Z - displayed.Z) : null; } }
    internal Position AbsolutePosition { get { return displayed; } }

    internal struct Position
    {
        public double X, Y, Z;
        public Position(double x, double y, double z) { X = x; Y = y; Z = z; }
        public Position Subtract(Position other) { return new Position(X - other.X, Y - other.Y, Z - other.Z); }
        public Position Add(Position other) { return new Position(X + other.X, Y + other.Y, Z + other.Z); }
        public Position Scale(double factor) { return new Position(X * factor, Y * factor, Z * factor); }
        public double Length { get { return Math.Sqrt(X * X + Y * Y + Z * Z); } }
    }

    public HeadPositionTracker() { Reset(); }

    public void Reset()
    {
        Calibration = "needs_background";
        State = "inactive";
        Confidence = 0;
        hasPosition = false;
        sampleCount = 0;
        goodCount = 0;
    }

    public void CaptureBackground()
    {
        Reset();
        Calibration = "capturing_background";
    }

    public bool Center()
    {
        if (Calibration != "needs_center" && Calibration != "centering" && Calibration != "calibrated") return false;
        neutralCount = 0;
        neutralSum = new Position();
        Confidence = 0;
        State = "inactive";
        hasPosition = false;
        goodCount = 0;
        Calibration = "centering";
        return true;
    }

    public void MarkLost()
    {
        if (Calibration == "centering") neutralCount = 0;
        if (Calibration == "calibrated") State = "lost";
        Confidence = 0;
        goodCount = 0;
    }

    private static Position Project(int zone, double depth)
    {
        return new Position((zone % 8 - 3.5) / 4 * HalfWidth * depth,
            (3.5 - zone / 8) / 4 * HalfWidth * depth, depth);
    }

    private void AddBackground(int[] frame)
    {
        for (int zone = 0; zone < 64; zone++) samples[zone, sampleCount] = frame[zone];
        if (++sampleCount < BackgroundFrames) return;
        for (int zone = 0; zone < 64; zone++)
        {
            int count = 0;
            for (int i = 0; i < BackgroundFrames; i++)
            {
                int value = samples[zone, i];
                if (value > 0 && value < 4000) sorted[count++] = value;
            }
            Array.Sort(sorted, 0, count);
            // Learn recurring close surfaces even if they intermittently disappear.
            background[zone] = count >= BackgroundFrames / 3 ? sorted[count / 2] : 0;
            margin[zone] = count >= BackgroundFrames / 3
                ? Math.Max(65, Math.Min(180, sorted[(count - 1) * 3 / 4] - sorted[count / 4] + 45))
                : 65;
        }
        Calibration = "needs_center";
    }

    public void Update(int[] frame, double now, double smoothing)
    {
        if (Calibration == "capturing_background") { AddBackground(frame); return; }
        bool centering = Calibration == "centering";
        if (!centering && Calibration != "calibrated") return;

        Position measured;
        double confidence;
        if (!TryMeasure(frame, centering, out measured, out confidence))
        {
            MarkLost();
            return;
        }
        Confidence = confidence;
        if (centering)
        {
            if (neutralCount == 0 || measured.Subtract(neutralSum.Scale(1.0 / neutralCount)).Length > 85)
            {
                neutralCount = 0;
                neutralSum = new Position();
            }
            neutralSum = neutralSum.Add(measured);
            if (++neutralCount < NeutralFrames) return;
            displayed = lastMeasured = neutral = neutralSum.Scale(1.0 / neutralCount);
            lastUpdate = now;
            hasPosition = true;
            goodCount = 3;
            State = "tracking";
            Calibration = "calibrated";
            return;
        }

        if (goodCount > 0 && measured.Subtract(lastMeasured).Length > 160)
        {
            MarkLost();
            return;
        }
        lastMeasured = measured;
        if (++goodCount < 3)
        {
            State = "reacquiring";
            return;
        }
        goodCount = 3;
        double dt = Math.Min(0.12, Math.Max(0, now - lastUpdate));
        lastUpdate = now;
        double retention = Math.Pow(smoothing, dt * 15);
        Position step = measured.Subtract(displayed).Scale(1 - retention);
        // Limit movement on all updates so recovery from a long loss is gradual.
        double distance = step.Length;
        if (distance > 650 * dt) step = step.Scale(650 * dt / distance);
        displayed = displayed.Add(step);
        State = "tracking";
    }

    private bool TryMeasure(int[] frame, bool centering, out Position best, out double confidence)
    {
        for (int i = 0; i < 64; i++)
        {
            int value = frame[i];
            Position point = Project(i, value);
            foreground[i] = value >= 250 && value <= 1800 &&
                (background[i] == 0 || value < background[i] - margin[i]) &&
                (centering ? Math.Abs(point.X) <= 250 && Math.Abs(point.Y) <= 240
                : point.Subtract(neutral).Length <= 420);
            visited[i] = false;
        }
        best = new Position();
        confidence = 0;
        double bestScore = 0;
        for (int start = 0; start < 64; start++)
        {
            if (!foreground[start] || visited[start]) continue;
            int size = 1;
            component[0] = start;
            visited[start] = true;
            Position sum = new Position();
            double top = double.MinValue, bottom = double.MaxValue;
            for (int head = 0; head < size; head++)
            {
                int cell = component[head];
                Position point = Project(cell, frame[cell]);
                sum = sum.Add(point);
                top = Math.Max(top, point.Y);
                bottom = Math.Min(bottom, point.Y);
                for (int row = Math.Max(0, cell / 8 - 1); row <= Math.Min(7, cell / 8 + 1); row++)
                for (int col = Math.Max(0, cell % 8 - 1); col <= Math.Min(7, cell % 8 + 1); col++)
                {
                    int next = row * 8 + col;
                    if (!foreground[next] || visited[next] || Math.Abs(frame[next] - frame[cell]) > 115) continue;
                    visited[next] = true;
                    component[size++] = next;
                }
            }
            if (size < 3) continue;
            int support = size;
            if (top - bottom > 235)
            {
                // Favor the top of a tall foreground cluster that may include shoulders.
                support = 0;
                sum = new Position();
                for (int i = 0; i < size; i++)
                {
                    int cell = component[i];
                    Position point = Project(cell, frame[cell]);
                    if (top - point.Y > 205) continue;
                    support++;
                    sum = sum.Add(point);
                }
                if (support < 3) continue;
            }
            Position center = sum.Scale(1.0 / support);
            Position reference = centering ? new Position(0, 0, center.Z)
                : goodCount > 0 ? lastMeasured : displayed;
            double separation = center.Subtract(reference).Length;
            if (centering ? separation > 200 : separation > (goodCount > 0 ? 165 : 320)) continue;
            double quality = Math.Min(0.96, 0.43 + 0.055 * Math.Min(support, 9) - 0.00065 * separation);
            double score = quality - 0.0012 * separation;
            if (quality < 0.42 || score <= bestScore) continue;
            bestScore = score;
            best = center;
            confidence = quality;
        }
        return confidence > 0;
    }
}

internal sealed class MarkerTracker
{
    private const int CalibrationFrames = 18;
    private const int FootprintWindow = 7;
    private readonly int[,] calibration = new int[64, CalibrationFrames];
    private readonly int[] depths = new int[CalibrationFrames];
    private Coordinate neutral, neutralPlane, previous, displayed, pending;
    private int collected, confirmations, misses, selectedSeed = -1;
    private int neutralFirst, neutralSecond, neutralMatches;
    private readonly double[] footprintColumns = new double[FootprintWindow];
    private readonly double[] footprintRows = new double[FootprintWindow];
    private readonly double[] medianScratch = new double[FootprintWindow];
    private int footprintCount, footprintIndex;
    private ulong footprintZones;
    private double lastTime;
    public int First { get; private set; }
    public int Second { get; private set; }
    public double Confidence { get; private set; }
    public string State { get; private set; }
    public string Calibration { get; private set; }
    private double ZoneMillimeters { get { return neutral.Depth * HeadPositionTracker.HalfWidth / 4; } }
    public double? X { get { return Calibration == "calibrated" ? (double?)((displayed.Column - neutralPlane.Column) * ZoneMillimeters) : null; } }
    public double? Y { get { return Calibration == "calibrated" ? (double?)((neutralPlane.Row - displayed.Row) * ZoneMillimeters) : null; } }
    public double? Z { get { return Calibration == "calibrated" ? (double?)(neutral.Depth - displayed.Depth) : null; } }
    public HeadPositionTracker.Position AbsolutePosition
    {
        get {
            return new HeadPositionTracker.Position((displayed.Column - 3.5) * ZoneMillimeters,
                (3.5 - displayed.Row) * ZoneMillimeters, displayed.Depth);
        }
    }

    private struct Coordinate
    {
        public double Column, Row, Depth;
        public Coordinate(double col, double row, double depth) { Column = col; Row = row; Depth = depth; }
    }

    public MarkerTracker() { Reset(); }

    public void Reset()
    {
        Calibration = "needs_center";
        State = "inactive";
        selectedSeed = -1;
        MarkLost();
    }

    public void Center(int zone = -1)
    {
        selectedSeed = zone;
        collected = 0;
        Calibration = "centering";
        State = "inactive";
        MarkLost();
    }

    public void MarkLost(bool keepNeutralEvidence = false)
    {
        First = Second = -1;
        Confidence = 0;
        confirmations = 0;
        footprintCount = footprintIndex = 0;
        footprintZones = 0;
        if (!keepNeutralEvidence) neutralMatches = 0;
        if (Calibration == "calibrated")
        {
            if (misses < 3) misses++;
            State = "lost";
        }
        if (Calibration == "centering") collected = 0;
    }

    private static Coordinate At(int zone, int[] frame) { return new Coordinate(zone % 8, zone / 8, frame[zone]); }
    private static bool InRange(int depth, int near, int far) { return depth > 0 && depth < 4000 && depth >= near && depth <= far; }
    private static double Clamp(double value, double near, double far) { return Math.Min(far, Math.Max(near, value)); }
    private static double Distance(Coordinate a, Coordinate b)
    {
        double x = a.Column - b.Column, y = a.Row - b.Row;
        return Math.Sqrt(x * x + y * y);
    }

    private static bool NextTo(int zone, int anchor)
    {
        return anchor >= 0 && Math.Abs(zone % 8 - anchor % 8) + Math.Abs(zone / 8 - anchor / 8) == 1;
    }

    private static Coordinate Footprint(int[] frame, int first, int second, int near, int far, out ulong mask)
    {
        double depth = second < 0 ? frame[first] : (frame[first] + frame[second]) / 2.0;
        int col = 0, row = 0, count = 0;
        mask = 0;
        for (int zone = 0; zone < 64; zone++)
        {
            bool primary = zone == first || zone == second;
            if (!primary && (!(NextTo(zone, first) || NextTo(zone, second)) ||
                !InRange(frame[zone], near, far) || Math.Abs(frame[zone] - depth) > 25)) continue;
            mask |= 1UL << zone;
            col += zone % 8;
            row += zone / 8;
            count++;
        }
        return new Coordinate((double)col / count, (double)row / count, depth);
    }

    private Coordinate CalibrateFootprint(int first, int second, int near, int far, Coordinate anchor)
    {
        var frame = new int[64];
        var columns = new double[CalibrationFrames];
        var rows = new double[CalibrationFrames];
        int count = 0;
        for (int n = 0; n < CalibrationFrames; n++)
        {
            for (int zone = 0; zone < 64; zone++) frame[zone] = calibration[zone, n];
            bool firstValid = InRange(frame[first], near, far) && Math.Abs(frame[first] - anchor.Depth) <= 45;
            bool secondValid = second >= 0 && InRange(frame[second], near, far) &&
                Math.Abs(frame[second] - anchor.Depth) <= 45;
            if (!firstValid && !secondValid) continue;
            int sampleFirst = firstValid ? first : second;
            int sampleSecond = firstValid && secondValid && Math.Abs(frame[first] - frame[second]) <= 32 ? second : -1;
            ulong ignored;
            Coordinate point = Footprint(frame, sampleFirst, sampleSecond, near, far, out ignored);
            columns[count] = point.Column;
            rows[count++] = point.Row;
        }
        if (count == 0) return anchor;
        Array.Sort(columns, 0, count);
        Array.Sort(rows, 0, count);
        return new Coordinate(columns[count / 2], rows[count / 2], anchor.Depth);
    }

    private double FootprintMedian(double[] values)
    {
        Array.Copy(values, medianScratch, footprintCount);
        Array.Sort(medianScratch, 0, footprintCount);
        return medianScratch[footprintCount / 2];
    }

    private void CollectNeutral(int[] frame, double now, int near, int far)
    {
        for (int i = 0; i < 64; i++) calibration[i, collected] = frame[i];
        if (++collected < CalibrationFrames) return;
        collected = 0;
        int best = -1;
        double score = double.NegativeInfinity;
        Coordinate center = new Coordinate(3.5, 3.5, 0);
        Coordinate anchor = new Coordinate();
        for (int zone = 0; zone < 64; zone++)
        {
            if (selectedSeed >= 0 && selectedSeed != zone) continue;
            int count = 0;
            for (int n = 0; n < CalibrationFrames; n++)
            {
                int depth = calibration[zone, n];
                if (InRange(depth, near, far)) depths[count++] = depth;
            }
            if (count < 11) continue;
            Array.Sort(depths, 0, count);
            if (depths[count * 3 / 4] - depths[count / 4] > 45) continue;
            Coordinate point = new Coordinate(zone % 8, zone / 8, depths[count / 2]);
            double rank = count - CalibrationFrames * 0.23 * Distance(point, center);
            if (rank <= score) continue;
            best = zone;
            score = rank;
            anchor = point;
        }
        if (best < 0) return;
        int paired = -1, overlap = 8;
        double pairedDepth = 0;
        for (int zone = 0; zone < 64; zone++)
        {
            if (Math.Abs(zone % 8 - best % 8) + Math.Abs(zone / 8 - best / 8) != 1) continue;
            int count = 0;
            for (int n = 0; n < CalibrationFrames; n++)
            {
                int a = calibration[best, n], b = calibration[zone, n];
                if (InRange(a, near, far) && InRange(b, near, far) &&
                    Math.Abs(a - anchor.Depth) <= 45 && Math.Abs(a - b) <= 32)
                    depths[count++] = b;
            }
            if (count <= overlap) continue;
            Array.Sort(depths, 0, count);
            paired = zone;
            overlap = count;
            pairedDepth = depths[count / 2];
        }
        if (paired >= 0)
            anchor = new Coordinate((anchor.Column + paired % 8) / 2,
                (anchor.Row + paired / 8) / 2, (anchor.Depth + pairedDepth) / 2);
        neutral = previous = anchor;
        neutralPlane = displayed = CalibrateFootprint(best, paired, near, far, anchor);
        neutralFirst = best;
        neutralSecond = paired;
        First = InRange(frame[best], near, far) && Math.Abs(frame[best] - anchor.Depth) <= 85 ? best : -1;
        Second = First >= 0 && paired >= 0 && InRange(frame[paired], near, far) &&
            Math.Abs(frame[best] - frame[paired]) <= 32 ? paired : -1;
        lastTime = now;
        misses = 0;
        Calibration = "calibrated";
        State = First >= 0 ? "tracking" : "lost";
        if (First >= 0)
        {
            Footprint(frame, First, Second, near, far, out footprintZones);
            Confidence = 0.6;
        }
        else MarkLost();
    }

    private double CandidateScore(Coordinate point)
    {
        int firstRow = neutralFirst / 8;
        int secondRow = neutralSecond >= 0 ? neutralSecond / 8 : firstRow;
        if (point.Row < Math.Min(firstRow, secondRow) - 1 ||
            point.Row > Math.Max(firstRow, secondRow) + 1) return double.PositiveInfinity;
        double centerDistance = Distance(point, neutral);
        double previousDistance = Distance(point, previous);
        double depthChange = Math.Abs(point.Depth - previous.Depth);
        if (centerDistance > 2.6 || previousDistance > (misses >= 3 ? 1.8 : 1.45) || depthChange > (misses >= 3 ? 100 : 85))
            return double.PositiveInfinity;
        return previousDistance * 0.95 + depthChange / 65 + centerDistance * 0.36;
    }

    public void Update(int[] frame, double now, int near, int far, double smoothing)
    {
        if (Calibration == "centering") { CollectNeutral(frame, now, near, far); return; }
        if (Calibration != "calibrated") return;

        Coordinate firstNeutral = At(neutralFirst, frame);
        Coordinate secondNeutral = neutralSecond >= 0 ? At(neutralSecond, frame) : firstNeutral;
        bool matchesNeutral = InRange((int)firstNeutral.Depth, near, far) && InRange((int)secondNeutral.Depth, near, far) &&
            Math.Abs(firstNeutral.Depth - secondNeutral.Depth) <= 32 &&
            Math.Abs((firstNeutral.Depth + secondNeutral.Depth) / 2 - neutral.Depth) <= 50;
        neutralMatches = matchesNeutral ? Math.Min(5, neutralMatches + 1) : 0;
        bool recoverNeutral = neutralMatches == 5 && (neutralSecond >= 0 || misses > 0);
        int best = recoverNeutral ? neutralFirst : -1;
        int partner = recoverNeutral ? neutralSecond : -1;
        double bestScore = double.PositiveInfinity, partnerScore = double.PositiveInfinity;
        if (recoverNeutral) bestScore = 0.65;
        for (int i = 0; !recoverNeutral && i < 64; i++)
        {
            if (!InRange(frame[i], near, far)) continue;
            double score = CandidateScore(At(i, frame));
            if (score >= bestScore) continue;
            best = i;
            bestScore = score;
        }
        if (best < 0) { MarkLost(true); return; }
        Coordinate a = At(best, frame);
        for (int i = 0; !recoverNeutral && i < 64; i++)
        {
            if (i == best || !InRange(frame[i], near, far)) continue;
            Coordinate b = At(i, frame);
            double score = CandidateScore(b);
            if (Distance(a, b) > 1.01 && score - bestScore < 0.22) { MarkLost(true); return; }
            if (Math.Abs(a.Column - b.Column) + Math.Abs(a.Row - b.Row) != 1 ||
                Math.Abs(a.Depth - b.Depth) > 32 || score >= partnerScore) continue;
            partner = i;
            partnerScore = score;
        }
        Coordinate other = partner >= 0 ? At(partner, frame) : a;
        Coordinate measured = new Coordinate((a.Column + other.Column) / 2,
            (a.Row + other.Row) / 2, (a.Depth + other.Depth) / 2);
        First = best;
        Second = partner;
        Coordinate footprint = Footprint(frame, best, partner, near, far, out footprintZones);
        Confidence = Clamp((partner >= 0 ? 0.86 : 0.69) - 0.13 * bestScore, 0.15, 0.86);
        if (misses > 0 && !recoverNeutral)
        {
            confirmations = confirmations > 0 && Distance(pending, measured) <= 1.1 &&
                Math.Abs(pending.Depth - measured.Depth) <= 50 ? confirmations + 1 : 1;
            pending = measured;
            if (confirmations < 3)
            {
                State = "reacquiring";
                Confidence *= 0.5;
                return;
            }
        }
        misses = 0;
        previous = measured;
        State = "tracking";
        double dt = Clamp(now - lastTime, 0, 0.12);
        lastTime = now;
        double gain = 1 - Math.Pow(smoothing, 15 * dt);
        footprintColumns[footprintIndex] = footprint.Column;
        footprintRows[footprintIndex] = footprint.Row;
        footprintIndex = (footprintIndex + 1) % FootprintWindow;
        footprintCount = Math.Min(footprintCount + 1, FootprintWindow);
        double x = FootprintMedian(footprintColumns);
        double y = FootprintMedian(footprintRows);
        Coordinate target = new Coordinate(x, y, measured.Depth);
        double planarStep = Distance(target, displayed);
        double planarGain = Math.Min(gain, 3.5 * dt / Math.Max(0.0001, planarStep));
        displayed.Column += (x - displayed.Column) * planarGain;
        displayed.Row += (y - displayed.Row) * planarGain;
        displayed.Depth += Clamp((measured.Depth - displayed.Depth) * gain, -650 * dt, 650 * dt);
    }

    public string SelectedZones
    {
        get {
            if (First < 0) return "";
            string text = ZoneName(First);
            return Second < 0 ? text : text + "|" + ZoneName(Second);
        }
    }

    public bool SupportsPlane(int zone) { return (footprintZones & (1UL << zone)) != 0; }

    public string SupportZones
    {
        get {
            var text = new StringBuilder();
            for (int zone = 0; zone < 64; zone++)
            {
                if (!SupportsPlane(zone)) continue;
                if (text.Length > 0) text.Append('|');
                text.Append(ZoneName(zone));
            }
            return text.ToString();
        }
    }

    private static string ZoneName(int zone)
    {
        return String.Format(CultureInfo.InvariantCulture, "y{0}x{1}", zone / 8, zone % 8);
    }
}

public sealed class LidarViewer : Form
{
    private static readonly Color Background = Color.FromArgb(20, 27, 36);
    private static readonly Color Foreground = Color.FromArgb(225, 233, 241);
    private static readonly Color Missing = Color.FromArgb(42, 52, 65);
    private static readonly double HalfWidth = HeadPositionTracker.HalfWidth;
    private static readonly Color[] Palette = {
        Color.FromArgb(255, 217, 111), Color.FromArgb(73, 201, 166),
        Color.FromArgb(70, 150, 226), Color.FromArgb(53, 71, 125)
    };

    private readonly ComboBox ports = new ComboBox();
    private readonly Button connect = new Button();
    private readonly Button startRecording = new Button();
    private readonly Button stopRecording = new Button();
    private readonly Label recordingStatus = Caption("Recording idle");
    private readonly Button captureBackground = new Button();
    private readonly Button centerHead = new Button();
    private readonly Label trackingStatus = Caption("Connect to begin position tracking");
    private readonly NumericUpDown positionSmoothing = new NumericUpDown {
        Minimum = 0, Maximum = 95, Increment = 5, Value = 55, Width = 52
    };
    private readonly HeadPositionTracker headTracker = new HeadPositionTracker();
    private readonly MarkerTracker markerTracker = new MarkerTracker();
    private readonly ComboBox trackingMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 155 };
    private readonly NumericUpDown markerNear = Distance(750, 1, 3998);
    private readonly NumericUpDown markerFar = Distance(1000, 2, 3999);
    private bool MarkerMode { get { return trackingMode.SelectedIndex == 1; } }
    private readonly Label status = new Label();
    private readonly NumericUpDown near = Distance(20, 0, 3998);
    private readonly NumericUpDown far = Distance(1500, 1, 3999);
    private readonly NumericUpDown smoothing = new NumericUpDown {
        Minimum = 0, Maximum = 95, Increment = 5, Width = 56
    };
    private readonly DrawingPanel grid = new DrawingPanel();
    private readonly DrawingPanel cloud = new DrawingPanel();
    private readonly Timer polling = new Timer { Interval = 30 };
    private readonly Stopwatch clock = new Stopwatch();
    private readonly Stopwatch recordingClock = new Stopwatch();
    private readonly string recordingFolder = Path.GetFullPath(Path.Combine(
        Environment.GetEnvironmentVariable("CHICKEN_LIDAR_DIR") ?? Environment.CurrentDirectory, "Recordings"));
    private readonly byte[] serialBuffer = new byte[8192];
    private readonly float[] depths = new float[64];
    private SerialPort serial;
    private FrameReader reader;
    private StreamWriter recording;
    private long recordedFrames;
    private long lastFrame = -1;
    private long rateStart;
    private int frames;
    private double fps;
    private bool frameStale;
    private long backgroundStart = -1;
    private double azimuth = -0.50;
    private double elevation = 0.30;
    private double zoom = 1;
    private Point? drag;

    public event Action<double, double, double> MarkerPositionAvailable;

    public LidarViewer() : this(false) { }

    public LidarViewer(bool flightDefaults)
    {
        Text = "Matrix LiDAR Viewer";
        ClientSize = new Size(1060, 610);
        MinimumSize = new Size(745, 460);
        StartPosition = FormStartPosition.CenterScreen;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(layout);

        var controls = new FlowLayoutPanel {
            AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(8), WrapContents = true
        };
        ports.Width = 78;
        RefreshPorts("");
        ports.DropDown += delegate { RefreshPorts(ports.Text); };
        connect.Text = "Connect";
        connect.AutoSize = true;
        connect.Click += delegate { if (serial == null) Connect(); else Disconnect("Disconnected"); };
        controls.Controls.AddRange(new Control[] {
            Caption("Port"), ports, connect, Caption("Near (mm)"), near,
            Caption("Far (mm)"), far, Caption("Smoothing (%)"), smoothing
        });
        startRecording.Text = "Start Recording";
        startRecording.AutoSize = true;
        startRecording.Enabled = false;
        startRecording.Click += delegate { StartRecording(); };
        stopRecording.Text = "Stop Recording";
        stopRecording.AutoSize = true;
        stopRecording.Enabled = false;
        stopRecording.Click += delegate { StopRecording(); };
        var openFolder = new Button { Text = "Open Recording Folder", AutoSize = true };
        openFolder.Click += delegate { OpenRecordingFolder(); };
        controls.SetFlowBreak(smoothing, true);
        controls.Controls.AddRange(new Control[] { startRecording, stopRecording, openFolder, recordingStatus });
        controls.SetFlowBreak(recordingStatus, true);
        captureBackground.Text = "Capture Background";
        captureBackground.AutoSize = true;
        captureBackground.Enabled = false;
        captureBackground.Click += delegate {
            headTracker.Reset();
            backgroundStart = clock.ElapsedMilliseconds + 5000;
            UpdateTrackingStatus();
        };
        centerHead.Text = "Center / Calibrate";
        centerHead.AutoSize = true;
        centerHead.Enabled = false;
        centerHead.Click += delegate {
            if (MarkerMode) markerTracker.Center();
            else headTracker.Center();
            UpdateTrackingStatus();
        };
        trackingMode.Items.AddRange(new object[] { "Head tracking", "Reflective marker" });
        trackingMode.SelectedIndex = 0;
        trackingMode.SelectedIndexChanged += delegate {
            markerTracker.MarkLost();
            headTracker.MarkLost();
            UpdateTrackingStatus();
            Redraw();
        };
        markerNear.ValueChanged += delegate {
            if (markerNear.Value >= markerFar.Value) markerFar.Value = markerNear.Value + 1;
            markerTracker.MarkLost();
        };
        markerFar.ValueChanged += delegate {
            if (markerFar.Value <= markerNear.Value) markerNear.Value = markerFar.Value - 1;
            markerTracker.MarkLost();
        };
        controls.Controls.AddRange(new Control[] {
            trackingMode, captureBackground, centerHead, Caption("Position smoothing (%)"), positionSmoothing
        });
        controls.SetFlowBreak(positionSmoothing, true);
        controls.Controls.AddRange(new Control[] { Caption("Marker min (mm)"), markerNear, Caption("Marker max (mm)"), markerFar });
        controls.SetFlowBreak(markerFar, true);
        controls.Controls.Add(trackingStatus);
        near.ValueChanged += delegate {
            if (near.Value >= far.Value) far.Value = near.Value + 1;
            Redraw();
        };
        far.ValueChanged += delegate {
            if (far.Value <= near.Value) near.Value = far.Value - 1;
            Redraw();
        };
        layout.Controls.Add(controls, 0, 0);
        layout.SetColumnSpan(controls, 2);

        grid.Paint += DrawGrid;
        grid.MouseClick += delegate(object sender, MouseEventArgs e) {
            if (!MarkerMode || serial == null || e.Button != MouseButtons.Left) return;
            int size = Math.Min((grid.Width - 20) / 8, (grid.Height - 60) / 8);
            if (size < 12) return;
            int x = e.X - (grid.Width - size * 8) / 2, y = e.Y - 32;
            if (x < 0 || y < 0 || x >= size * 8 || y >= size * 8) return;
            markerTracker.Center(y / size * 8 + x / size);
            UpdateTrackingStatus();
            Redraw();
        };
        cloud.Paint += DrawCloud;
        cloud.MouseDown += delegate(object sender, MouseEventArgs e) {
            if (e.Button != MouseButtons.Left) return;
            drag = e.Location;
            cloud.Capture = true;
            cloud.Focus();
        };
        cloud.MouseMove += delegate(object sender, MouseEventArgs e) {
            if (!drag.HasValue) return;
            azimuth += (e.X - drag.Value.X) * 0.012;
            elevation = Math.Max(-1.5, Math.Min(1.5, elevation + (e.Y - drag.Value.Y) * 0.012));
            drag = e.Location;
            cloud.Invalidate();
        };
        cloud.MouseUp += delegate { cloud.Capture = false; drag = null; };
        cloud.MouseCaptureChanged += delegate { if (!cloud.Capture) drag = null; };
        cloud.MouseWheel += delegate(object sender, MouseEventArgs e) {
            zoom = Math.Max(0.4, Math.Min(15, zoom * Math.Pow(1.15, e.Delta / 120.0)));
            cloud.Invalidate();
        };
        cloud.MouseDoubleClick += delegate {
            azimuth = -0.50; elevation = 0.30; zoom = 1;
            cloud.Invalidate();
        };
        layout.Controls.Add(grid, 0, 1);
        layout.Controls.Add(cloud, 1, 1);

        status.Text = "Disconnected";
        status.AutoSize = true;
        status.Padding = new Padding(10, 3, 10, 7);
        layout.Controls.Add(status, 0, 2);
        layout.SetColumnSpan(status, 2);
        polling.Tick += Poll;
        if (flightDefaults)
        {
            trackingMode.SelectedIndex = 1;
            markerNear.Value = 400;
            markerFar.Value = 700;
            smoothing.Value = 75;
            positionSmoothing.Value = 75;
        }
        UpdateTrackingStatus();
    }

    private static NumericUpDown Distance(int value, int minimum, int maximum)
    {
        return new NumericUpDown {
            Minimum = minimum, Maximum = maximum,
            Value = value, Increment = 10, Width = 72
        };
    }

    private static Label Caption(string text)
    {
        return new Label { AutoSize = true, Text = text, Margin = new Padding(9, 7, 2, 0) };
    }

    private void RefreshPorts(string selected)
    {
        string[] available = SerialPort.GetPortNames();
        Array.Sort(available, StringComparer.OrdinalIgnoreCase);
        ports.Items.Clear();
        ports.Items.AddRange(available);
        ports.Text = selected;
    }

    private void Connect()
    {
        string name = ports.Text.Trim().ToUpperInvariant();
        if (!Regex.IsMatch(name, @"\ACOM[1-9][0-9]*\z"))
        {
            status.Text = "Select or enter a COM port.";
            return;
        }
        try
        {
            serial = new SerialPort(name, 115200, Parity.None, 8, StopBits.One) {
                Handshake = Handshake.None, DtrEnable = true, RtsEnable = true, ReadTimeout = 25
            };
            serial.Open();
            reader = new FrameReader();
            clock.Restart();
            rateStart = 0;
            lastFrame = -1;
            frameStale = false;
            frames = 0;
            fps = 0;
            Array.Clear(depths, 0, depths.Length);
            ports.Enabled = false;
            connect.Text = "Disconnect";
            startRecording.Enabled = true;
            UpdateTrackingStatus();
            UpdateStatus("Waiting for a complete frame", 0);
            polling.Start();
        }
        catch (UnauthorizedAccessException e) { Disconnect(name + " unavailable. " + e.Message); }
        catch (IOException e) { Disconnect(name + " unavailable. " + e.Message); }
        catch (ArgumentException e) { Disconnect(e.Message); }
    }

    private void Disconnect(string message)
    {
        polling.Stop();
        StopRecording();
        if (serial != null)
        {
            try { serial.Dispose(); }
            catch (IOException) { }
            serial = null;
        }
        ports.Enabled = true;
        connect.Text = "Connect";
        startRecording.Enabled = false;
        headTracker.Reset();
        markerTracker.Reset();
        backgroundStart = -1;
        UpdateTrackingStatus();
        status.Text = message;
        Array.Clear(depths, 0, depths.Length);
        Redraw();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (serial != null) Disconnect("Disconnected");
            polling.Dispose();
        }
        base.Dispose(disposing);
    }

    private void Poll(object sender, EventArgs e)
    {
        if (recording != null) UpdateRecordingStatus("Recording");
        try
        {
            int before = frames;
            int available = Math.Min(serial.BytesToRead, serialBuffer.Length);
            if (available > 0)
            {
                int count = serial.Read(serialBuffer, 0, available);
                reader.Push(serialBuffer, count, AcceptFrame);
            }
            if (frames != before) Redraw();
            long now = clock.ElapsedMilliseconds;
            if (now - rateStart >= 1000)
            {
                fps = frames * 1000.0 / (now - rateStart);
                frames = 0;
                rateStart = now;
            }
            if (lastFrame < 0) UpdateStatus("Waiting for a complete frame", 0);
            else if (now - lastFrame >= 1500)
            {
                if (!frameStale)
                {
                    frameStale = true;
                    headTracker.MarkLost();
                    markerTracker.MarkLost();
                    Array.Clear(depths, 0, depths.Length);
                    Redraw();
                }
                UpdateStatus("No recent frames", 0);
            }
            else UpdateStatus(null, fps);
            UpdateTrackingStatus();
        }
        catch (TimeoutException) { }
        catch (IOException ex) { Disconnect("Serial connection lost. " + ex.Message); }
        catch (InvalidOperationException ex) { Disconnect("Serial connection closed. " + ex.Message); }
        catch (UnauthorizedAccessException ex) { Disconnect("Serial connection unavailable. " + ex.Message); }
    }

    private void UpdateStatus(string message, double rate)
    {
        string state = message == null ? "" : "  |  " + message;
        status.Text = String.Format(
            "{0}  |  {1:0.0} fps{2}  |  {3} bytes  |  Rows +{4} / -{5}  |  {6} frames",
            serial.PortName, rate, state, reader.BytesReceived, reader.RowsAccepted,
            reader.RowsRejected, reader.FramesReceived);
    }

    private void AcceptFrame(int[] frame)
    {
        long now = clock.ElapsedMilliseconds;
        if (backgroundStart >= 0 && now >= backgroundStart)
        {
            backgroundStart = -1;
            headTracker.CaptureBackground();
        }
        if (lastFrame >= 0 && now - lastFrame >= 1500)
        {
            headTracker.MarkLost();
            markerTracker.MarkLost();
        }
        double smoothingAmount = (double)positionSmoothing.Value / 100;
        if (MarkerMode) markerTracker.Update(frame, now / 1000.0, (int)markerNear.Value, (int)markerFar.Value, smoothingAmount);
        if (MarkerMode && markerTracker.State == "tracking" && markerTracker.X.HasValue && MarkerPositionAvailable != null)
            MarkerPositionAvailable(markerTracker.X.Value, markerTracker.Y.Value, markerTracker.Z.Value);
        if (!MarkerMode || headTracker.Calibration == "capturing_background") headTracker.Update(frame, now / 1000.0, smoothingAmount);
        if (recording != null) RecordFrame(frame);
        float keep = now - lastFrame < 1500 ? (float)smoothing.Value / 100 : 0;
        for (int i = 0; i < depths.Length; i++)
        {
            int value = frame[i];
            if (value <= 0 || value >= 4000) depths[i] = 0;
            else depths[i] = depths[i] == 0 ? value : keep * depths[i] + (1 - keep) * value;
        }
        lastFrame = now;
        frameStale = false;
        frames++;
    }

    private void UpdateTrackingStatus()
    {
        markerNear.Enabled = markerFar.Enabled = MarkerMode;
        if (MarkerMode)
        {
            captureBackground.Enabled = false;
            centerHead.Enabled = serial != null;
            if (serial == null) trackingStatus.Text = "Connect to begin marker tracking";
            else if (markerTracker.Calibration == "needs_center") trackingStatus.Text = "Hold neutral. Click Center / Calibrate or click the reflector's grid cell.";
            else if (markerTracker.Calibration == "centering") trackingStatus.Text = "Centering on a recurring marker return. Hold still.";
            else trackingStatus.Text = String.Format("{0}  |  Confidence {1:P0}  |  X {2:+0;-0;0}   Y {3:+0;-0;0}   Z {4:+0;-0;0} mm  |  {5}",
                markerTracker.State == "tracking" ? "Marker tracking" : "Marker " + markerTracker.State + " (holding)",
                markerTracker.Confidence, markerTracker.X, markerTracker.Y, markerTracker.Z, markerTracker.SelectedZones);
            return;
        }
        string calibration = headTracker.Calibration;
        captureBackground.Enabled = serial != null && backgroundStart < 0 && calibration != "capturing_background";
        centerHead.Enabled = calibration == "needs_center" || calibration == "centering" || calibration == "calibrated";
        if (serial == null) trackingStatus.Text = "Connect to begin position tracking";
        else if (backgroundStart >= 0) trackingStatus.Text = String.Format("Step out of view  |  Capture in {0:0.0} s",
            Math.Max(0, backgroundStart - clock.ElapsedMilliseconds) / 1000.0);
        else if (calibration == "capturing_background") trackingStatus.Text = "Capturing background  |  Stay out of view";
        else if (calibration == "needs_background") trackingStatus.Text = "Capture the empty scene to start";
        else if (calibration == "needs_center") trackingStatus.Text = "Sit in your neutral position and click Center / Calibrate";
        else if (calibration == "centering") trackingStatus.Text = "Centering  |  Face the sensor and hold still";
        else
        {
            string state = headTracker.State == "tracking" ? "Tracking" :
                headTracker.State == "lost" ? "Tracking lost (holding)" : "Reacquiring (holding)";
            trackingStatus.Text = String.Format("{0}  |  Confidence {1:P0}  |  X {2:+0;-0;0}   Y {3:+0;-0;0}   Z {4:+0;-0;0} mm",
                state, headTracker.Confidence, headTracker.X, headTracker.Y, headTracker.Z);
        }
    }

    private void StartRecording()
    {
        if (serial == null || recording != null) return;
        try
        {
            Directory.CreateDirectory(recordingFolder);
            string recordingFile = "lidar-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff'Z'", CultureInfo.InvariantCulture) + ".csv";
            recording = new StreamWriter(new FileStream(Path.Combine(recordingFolder, recordingFile),
                FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
            var header = new StringBuilder("elapsed_ms,frame_number");
            for (int i = 0; i < 64; i++) header.AppendFormat(CultureInfo.InvariantCulture, ",y{0}_x{1}_mm", i / 8, i % 8);
            header.Append(",head_x_mm,head_y_mm,head_z_mm,head_confidence,head_tracking_state,head_calibration_state");
            header.Append(",tracking_mode,marker_zones,marker_x_mm,marker_y_mm,marker_z_mm,marker_confidence,marker_tracking_state,marker_calibration_state,marker_support_zones");
            recording.WriteLine(header.ToString());
            recordedFrames = 0;
            recordingClock.Restart();
            startRecording.Enabled = false;
            stopRecording.Enabled = true;
            UpdateRecordingStatus("Recording");
        }
        catch (IOException ex) { StopRecording(ex.Message); }
        catch (UnauthorizedAccessException ex) { StopRecording(ex.Message); }
    }

    private void RecordFrame(int[] frame)
    {
        try
        {
            var row = new StringBuilder(400);
            row.AppendFormat(CultureInfo.InvariantCulture, "{0:F3},{1}",
                recordingClock.Elapsed.TotalMilliseconds, recordedFrames + 1);
            foreach (int distance in frame) row.AppendFormat(CultureInfo.InvariantCulture, ",{0}", distance);
            if (MarkerMode)
            {
                row.Append(",,,,,,");
                row.AppendFormat(CultureInfo.InvariantCulture, ",marker,{0},{1:F3},{2:F3},{3:F3},{4:F3},{5},{6},{7}",
                    markerTracker.SelectedZones, markerTracker.X, markerTracker.Y, markerTracker.Z,
                    markerTracker.Confidence, markerTracker.State, markerTracker.Calibration, markerTracker.SupportZones);
            }
            else
            {
                row.AppendFormat(CultureInfo.InvariantCulture, ",{0:F3},{1:F3},{2:F3},{3:F3},{4},{5}",
                    headTracker.X, headTracker.Y, headTracker.Z, headTracker.Confidence, headTracker.State, headTracker.Calibration);
                row.Append(",head,,,,,,,,");
            }
            recording.WriteLine(row.ToString());
            recordedFrames++;
        }
        catch (IOException ex) { StopRecording(ex.Message); }
        catch (UnauthorizedAccessException ex) { StopRecording(ex.Message); }
    }

    private void StopRecording(string error = null)
    {
        if (recording == null && error == null) return;
        recordingClock.Stop();
        if (recording != null)
        {
            try { recording.Dispose(); }
            catch (IOException ex) { error = error ?? ex.Message; }
            catch (UnauthorizedAccessException ex) { error = error ?? ex.Message; }
            finally { recording = null; }
        }
        startRecording.Enabled = serial != null;
        stopRecording.Enabled = false;
        UpdateRecordingStatus(error == null ? "Saved" : "Recording error: " + error);
    }

    private void UpdateRecordingStatus(string state)
    {
        recordingStatus.Text = String.Format("{0}  |  {1:0.0} s  |  {2} frames",
            state, recordingClock.Elapsed.TotalSeconds, recordedFrames);
    }

    private void OpenRecordingFolder()
    {
        try
        {
            Directory.CreateDirectory(recordingFolder);
            Process.Start("explorer.exe", "\"" + recordingFolder + "\"");
        }
        catch (IOException ex) { ShowFolderError(ex.Message); }
        catch (UnauthorizedAccessException ex) { ShowFolderError(ex.Message); }
        catch (Win32Exception ex) { ShowFolderError(ex.Message); }
    }

    private void ShowFolderError(string message)
    {
        MessageBox.Show(this, message, "Could not open recording folder", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private void Redraw()
    {
        grid.Invalidate();
        cloud.Invalidate();
    }

    private Color DepthColor(float mm)
    {
        double scale = (mm - (double)near.Value) / (double)(far.Value - near.Value);
        double index = Math.Max(0, Math.Min(1, scale)) * (Palette.Length - 1);
        int start = Math.Min(Palette.Length - 2, (int)index);
        double mix = index - start;
        Color a = Palette[start], b = Palette[start + 1];
        return Color.FromArgb((int)(a.R + (b.R - a.R) * mix),
            (int)(a.G + (b.G - a.G) * mix), (int)(a.B + (b.B - a.B) * mix));
    }

    private bool VisibleDepth(float mm) { return mm > 0 && mm >= (float)near.Value && mm <= (float)far.Value; }

    private void DrawGrid(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Background);
        using (var ink = new SolidBrush(Foreground))
        using (var cell = new SolidBrush(Missing))
        using (var markerOutline = new Pen(Color.White, 2))
        using (var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.DrawString("Depth map (mm)", Font, ink, 12, 10);
            int size = Math.Min((grid.Width - 20) / 8, (grid.Height - 60) / 8);
            if (size < 12) return;
            int left = (grid.Width - size * 8) / 2;
            for (int i = 0; i < depths.Length; i++)
            {
                float depth = depths[i];
                bool visible = VisibleDepth(depth);
                cell.Color = visible ? DepthColor(depth) : Missing;
                ink.Color = visible && cell.Color.R + cell.Color.G + cell.Color.B > 450 ? Background : Foreground;
                var rect = new Rectangle(left + (i % 8) * size, 32 + (i / 8) * size, size - 2, size - 2);
                g.FillRectangle(cell, rect);
                g.DrawString(depth > 0 ? depth.ToString("0") : "\u2014", Font, ink, rect, centered);
                if (MarkerMode && markerTracker.SupportsPlane(i))
                {
                    markerOutline.Color = i == markerTracker.First || i == markerTracker.Second
                        ? Color.White : Color.Cyan;
                    markerOutline.DashStyle = markerTracker.State == "tracking" ? DashStyle.Solid : DashStyle.Dash;
                    g.DrawRectangle(markerOutline, rect.X + 1, rect.Y + 1, rect.Width - 2, rect.Height - 2);
                }
            }
            ink.Color = Foreground;
            g.DrawString("Yellow = near    Blue = far    Gray = outside range or no return", Font, ink, 12, 36 + 8 * size);
        }
    }

    private struct CloudPoint
    {
        public PointF Screen;
        public double Layer;
        public Color Color;
    }

    private void DrawCloud(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        double front = (double)far.Value;
        double centerZ = ((double)near.Value + front) / 2;
        double scale = Math.Min(cloud.Width, cloud.Height - 32) * 0.72 / front * zoom;
        double cosA = Math.Cos(azimuth), sinA = Math.Sin(azimuth);
        double cosE = Math.Cos(elevation), sinE = Math.Sin(elevation);
        Func<double, double, double, CloudPoint> project = (x, y, z) => {
            double dz = z - centerZ;
            double side = x * cosA + dz * sinA;
            double layer = dz * cosA - x * sinA;
            return new CloudPoint {
                Screen = new PointF((float)(cloud.Width / 2.0 + side * scale),
                    (float)(cloud.Height / 2.0 - (y * cosE - layer * sinE) * scale)),
                Layer = layer * cosE + y * sinE
            };
        };
        var points = new CloudPoint[64];
        int count = 0;
        for (int i = 0; i < depths.Length; i++)
        {
            float z = depths[i];
            if (!VisibleDepth(z)) continue;
            // Centers of equal cells on the nominal 60-degree square image plane.
            double x = (i % 8 - 3.5) / 4 * HalfWidth * z;
            double y = (3.5 - i / 8) / 4 * HalfWidth * z;
            CloudPoint point = project(x, y, z);
            point.Color = DepthColor(z);
            points[count++] = point;
        }
        Array.Sort(points, 0, count, System.Collections.Generic.Comparer<CloudPoint>.Create(
            (a, b) => b.Layer.CompareTo(a.Layer)));
        using (var guide = new Pen(Color.FromArgb(70, 87, 104)))
        using (var ink = new SolidBrush(Foreground))
        {
            PointF origin = project(0, 0, 0).Screen;
            double edge = front * HalfWidth;
            PointF[] corners = {
                project(-edge, -edge, front).Screen, project(edge, -edge, front).Screen,
                project(edge, edge, front).Screen, project(-edge, edge, front).Screen
            };
            g.DrawPolygon(guide, corners);
            foreach (PointF corner in corners) g.DrawLine(guide, origin, corner);
            g.FillEllipse(ink, origin.X - 3, origin.Y - 3, 6, 6);
            for (int i = 0; i < count; i++)
            {
                ink.Color = points[i].Color;
                PointF p = points[i].Screen;
                g.FillEllipse(ink, p.X - 4, p.Y - 4, 8, 8);
            }
            bool hasPosition = MarkerMode ? markerTracker.X.HasValue : headTracker.X.HasValue;
            if (hasPosition)
            {
                HeadPositionTracker.Position head = MarkerMode ? markerTracker.AbsolutePosition : headTracker.AbsolutePosition;
                PointF mark = project(head.X, head.Y, head.Z).Screen;
                bool tracking = (MarkerMode ? markerTracker.State : headTracker.State) == "tracking";
                guide.Color = tracking ? Color.White : Color.Silver;
                guide.DashStyle = tracking ? DashStyle.Solid : DashStyle.Dash;
                guide.Width = 2;
                g.DrawEllipse(guide, mark.X - 10, mark.Y - 10, 20, 20);
                g.DrawLine(guide, mark.X - 6, mark.Y, mark.X + 6, mark.Y);
                g.DrawLine(guide, mark.X, mark.Y - 6, mark.X, mark.Y + 6);
            }
            ink.Color = Foreground;
            g.DrawString("3D point cloud", Font, ink, 12, 10);
            g.DrawString("Drag to orbit   Scroll to zoom   Double-click to reset", Font, ink, 12, cloud.Height - 23);
        }
    }

    private sealed class DrawingPanel : Panel
    {
        public DrawingPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            Dock = DockStyle.Fill;
            SetStyle(ControlStyles.Selectable, true);
        }
    }
}
