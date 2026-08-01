using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

internal sealed class Ma2SlideTopologyReport
{
    public int Resolution { get; set; }
    public int SlideBranchCount { get; set; }
    public int SlideSegmentCount { get; set; }
    public int RootCaptureCount { get; set; }
    public int SelfCaptureCount { get; set; }
    public int CrossBranchCaptureCount { get; set; }
    public int OrphanConnectedSlideCount { get; set; }
    public int ZeroOrNegativeDurationCount { get; set; }
    public int RuntimeCollapsedDurationCount { get; set; }
    public int DeclaredSlideBranchCount { get; set; }

    public bool IsTopologySafe =>
        RootCaptureCount == 0 &&
        SelfCaptureCount == 0 &&
        CrossBranchCaptureCount == 0 &&
        OrphanConnectedSlideCount == 0 &&
        ZeroOrNegativeDurationCount == 0 &&
        RuntimeCollapsedDurationCount == 0;

    public override string ToString()
    {
        return string.Join(
            " ",
            "resolution=" + Resolution,
            "branches=" + SlideBranchCount,
            "segments=" + SlideSegmentCount,
            "rootCaptures=" + RootCaptureCount,
            "selfCaptures=" + SelfCaptureCount,
            "crossBranchCaptures=" + CrossBranchCaptureCount,
            "orphanCN=" + OrphanConnectedSlideCount,
            "nonPositiveDurations=" + ZeroOrNegativeDurationCount,
            "runtimeCollapsedDurations=" + RuntimeCollapsedDurationCount,
            "declaredBranches=" + DeclaredSlideBranchCount);
    }
}

internal static class Ma2SlideTopologySimulator
{
    private static readonly HashSet<string> SlideSuffixes = new HashSet<string>(StringComparer.Ordinal)
    {
        "SI_", "SCL", "SCR", "SUL", "SUR", "SSL", "SSR",
        "SV_", "SXL", "SXR", "SLL", "SLR", "SF_"
    };

    public static Ma2SlideTopologyReport AnalyzeFile(string path)
    {
        using (var reader = LCPackage.Manager.OpenText(path))
            return AnalyzeContent(reader.ReadToEnd());
    }

    public static Ma2SlideTopologyReport AnalyzeContent(string content)
    {
        var lines = content.Replace("\r\n", "\n").Split('\n');
        var resolution = ParseResolution(lines);
        var bpmEvents = new List<BpmEvent>();
        var stars = new List<StarRecord>();
        var slides = new List<SlideRecord>();
        var branchId = -1;
        var segmentIndex = 0;
        var declaredSlides = 0;

        for (var lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            if (string.IsNullOrWhiteSpace(lines[lineIndex]))
                continue;

            var fields = lines[lineIndex].Split('\t');
            var type = fields[0];
            if (type == "BPM" && fields.Length >= 4)
            {
                bpmEvents.Add(new BpmEvent(
                    ToTotalGrid(fields[1], fields[2], resolution),
                    float.Parse(fields[3], CultureInfo.InvariantCulture)));
                continue;
            }

            if ((type == "T_REC_SLD" || type == "T_REC_BSL") && fields.Length >= 2)
            {
                declaredSlides += int.Parse(fields[1], CultureInfo.InvariantCulture);
                continue;
            }

            if (type.EndsWith("STR", StringComparison.Ordinal) && fields.Length >= 4)
            {
                stars.Add(new StarRecord(
                    lineIndex,
                    ToTotalGrid(fields[1], fields[2], resolution),
                    int.Parse(fields[3], CultureInfo.InvariantCulture)));
                continue;
            }

            if (!IsSlide(type) || fields.Length < 7)
                continue;

            var isRoot = !type.StartsWith("CN", StringComparison.Ordinal);
            if (isRoot)
            {
                branchId++;
                segmentIndex = 0;
            }
            else
            {
                segmentIndex++;
            }

            slides.Add(new SlideRecord(
                lineIndex,
                branchId,
                segmentIndex,
                isRoot,
                ToTotalGrid(fields[1], fields[2], resolution),
                int.Parse(fields[3], CultureInfo.InvariantCulture),
                long.Parse(fields[4], CultureInfo.InvariantCulture),
                long.Parse(fields[5], CultureInfo.InvariantCulture),
                int.Parse(fields[6], CultureInfo.InvariantCulture)));
        }

        if (bpmEvents.Count == 0)
            throw new InvalidOperationException("MA2 topology simulation requires at least one BPM event.");

        var timeline = new BpmTimeline(resolution, bpmEvents);
        foreach (var star in stars)
        {
            foreach (var slide in slides)
            {
                if (slide.LineIndex > star.LineIndex && slide.IsRoot &&
                    slide.Grid == star.Grid && slide.StartPosition == star.Position)
                {
                    slide.HasParent = true;
                }
            }
        }

        var rootCaptures = 0;
        var selfCaptures = 0;
        var crossBranchCaptures = 0;
        foreach (var owner in slides)
        {
            foreach (var candidate in slides)
            {
                if (candidate.LineIndex < owner.LineIndex ||
                    candidate.Grid != owner.EndGrid ||
                    candidate.StartPosition != owner.EndPosition ||
                    candidate.HasParent)
                {
                    continue;
                }

                candidate.HasParent = owner.HasParent;
                candidate.AssignedBySlide = true;
                var expected = owner.BranchId == candidate.BranchId &&
                               candidate.SegmentIndex == owner.SegmentIndex + 1;
                if (!expected)
                {
                    if (candidate.IsRoot)
                        rootCaptures++;
                    if (ReferenceEquals(owner, candidate))
                        selfCaptures++;
                    if (owner.BranchId != candidate.BranchId)
                        crossBranchCaptures++;
                }
                break;
            }
        }

        var nonPositiveDuration = slides.Count(x => x.DurationGrid <= 0);
        var runtimeCollapsedDuration = slides.Count(x =>
            x.DurationGrid > 0 &&
            timeline.CalculateMsec(x.EndGrid) <= timeline.CalculateMsec(x.ShootGrid));

        return new Ma2SlideTopologyReport
        {
            Resolution = resolution,
            SlideBranchCount = slides.Count(x => x.IsRoot),
            SlideSegmentCount = slides.Count,
            RootCaptureCount = rootCaptures,
            SelfCaptureCount = selfCaptures,
            CrossBranchCaptureCount = crossBranchCaptures,
            OrphanConnectedSlideCount = slides.Count(x => !x.IsRoot && !x.AssignedBySlide),
            ZeroOrNegativeDurationCount = nonPositiveDuration,
            RuntimeCollapsedDurationCount = runtimeCollapsedDuration,
            DeclaredSlideBranchCount = declaredSlides
        };
    }

    private static int ParseResolution(IEnumerable<string> lines)
    {
        var values = lines
            .Select(line => line.Split('\t'))
            .Where(fields => fields.Length >= 2 && fields[0] == "RESOLUTION")
            .Select(fields => int.Parse(fields[1], CultureInfo.InvariantCulture))
            .ToArray();
        if (values.Length != 1 || values[0] <= 0)
            throw new InvalidOperationException("MA2 must contain exactly one positive RESOLUTION record.");
        return values[0];
    }

    private static bool IsSlide(string type)
    {
        if (type == "SHL")
            return true;
        if (type.Length < 5)
            return false;
        var prefix = type.Substring(0, 2);
        return (prefix == "NM" || prefix == "BR" || prefix == "CN") &&
               SlideSuffixes.Contains(type.Substring(2));
    }

    private static long ToTotalGrid(string barText, string gridText, int resolution)
    {
        return checked(
            long.Parse(barText, CultureInfo.InvariantCulture) * resolution +
            long.Parse(gridText, CultureInfo.InvariantCulture));
    }

    private sealed class SlideRecord
    {
        public SlideRecord(
            int lineIndex,
            int branchId,
            int segmentIndex,
            bool isRoot,
            long grid,
            int startPosition,
            long waitGrid,
            long durationGrid,
            int endPosition)
        {
            LineIndex = lineIndex;
            BranchId = branchId;
            SegmentIndex = segmentIndex;
            IsRoot = isRoot;
            Grid = grid;
            StartPosition = startPosition;
            WaitGrid = waitGrid;
            DurationGrid = durationGrid;
            EndPosition = endPosition;
        }

        public int LineIndex { get; private set; }
        public int BranchId { get; private set; }
        public int SegmentIndex { get; private set; }
        public bool IsRoot { get; private set; }
        public long Grid { get; private set; }
        public int StartPosition { get; private set; }
        public long WaitGrid { get; private set; }
        public long DurationGrid { get; private set; }
        public int EndPosition { get; private set; }
        public bool HasParent { get; set; }
        public bool AssignedBySlide { get; set; }
        public long ShootGrid => checked(Grid + WaitGrid);
        public long EndGrid => checked(ShootGrid + DurationGrid);
    }

    private sealed class StarRecord
    {
        public StarRecord(int lineIndex, long grid, int position)
        {
            LineIndex = lineIndex;
            Grid = grid;
            Position = position;
        }

        public int LineIndex { get; private set; }
        public long Grid { get; private set; }
        public int Position { get; private set; }
    }

    private sealed class BpmEvent
    {
        public BpmEvent(long grid, float bpm)
        {
            Grid = grid;
            Bpm = bpm;
        }

        public long Grid { get; private set; }
        public float Bpm { get; private set; }
    }

    private sealed class BpmTimeline
    {
        private readonly int _resolution;
        private readonly Segment[] _segments;

        public BpmTimeline(int resolution, IEnumerable<BpmEvent> events)
        {
            _resolution = resolution;
            var ordered = events
                .OrderBy(x => x.Grid)
                .GroupBy(x => x.Grid)
                .Select(x => x.Last())
                .ToArray();
            var result = new List<Segment>();
            var previousGrid = ordered[0].Grid;
            var previousBpm = ordered[0].Bpm;
            var previousMsec = 0f;
            result.Add(new Segment(previousGrid, previousBpm, previousMsec));
            for (var i = 1; i < ordered.Length; i++)
            {
                previousMsec += FourBeat(ordered[i].Grid - previousGrid) * 60000f / previousBpm;
                result.Add(new Segment(ordered[i].Grid, ordered[i].Bpm, previousMsec));
                previousGrid = ordered[i].Grid;
                previousBpm = ordered[i].Bpm;
            }
            _segments = result.ToArray();
        }

        public float CalculateMsec(long grid)
        {
            var segment = _segments[0];
            for (var i = _segments.Length - 1; i >= 0; i--)
            {
                if (_segments[i].Grid <= grid)
                {
                    segment = _segments[i];
                    break;
                }
            }
            return segment.Msec + FourBeat(grid - segment.Grid) * 60000f / segment.Bpm;
        }

        private float FourBeat(long grid)
        {
            return (float)grid / _resolution * 4f;
        }

        private sealed class Segment
        {
            public Segment(long grid, float bpm, float msec)
            {
                Grid = grid;
                Bpm = bpm;
                Msec = msec;
            }

            public long Grid { get; private set; }
            public float Bpm { get; private set; }
            public float Msec { get; private set; }
        }
    }
}
