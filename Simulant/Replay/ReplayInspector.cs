using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Simulant.Replay
{
    /// <summary>离线导出回放包清单；不连接客户端，也不执行记录中的任何动作。</summary>
    public static class ReplayInspector
    {
        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

        private sealed class PacketGroup
        {
            internal ushort Opcode;
            internal int Length;
            internal long Count;
            internal uint FirstMs, LastMs;
            internal ReplayPacketClassification Classification;
        }

        internal static string ValidateOutputDirectory(string input, string outputDirectory)
        {
            var output = Path.GetFullPath(outputDirectory);
            var comparedOutput = output.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var sourceDirectory = Path.GetDirectoryName(input).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (string.Equals(comparedOutput, sourceDirectory, StringComparison.OrdinalIgnoreCase) ||
                comparedOutput.StartsWith(sourceDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The output folder cannot be inside the replay folder.", nameof(outputDirectory));

            if (Directory.Exists(output) || File.Exists(output))
                throw new IOException("The output folder already exists. Choose a new one so nothing gets overwritten.");

            for (var ancestor = new DirectoryInfo(output); ancestor != null; ancestor = ancestor.Parent)
                if (ancestor.Exists && (ancestor.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("The output path goes through a folder link, so it might end up in the replay folder. Use the real folder.");

            return output;
        }

        public static ReplayInspectionResult Export(string inputPath, string outputDirectory, string profile = null)
        {
            if (string.IsNullOrWhiteSpace(inputPath))
                throw new ArgumentException("Choose a replay file.", nameof(inputPath));

            if (string.IsNullOrWhiteSpace(outputDirectory))
                throw new ArgumentException("Choose an output folder.", nameof(outputDirectory));

            var input = Path.GetFullPath(inputPath);
            var output = ValidateOutputDirectory(input, outputDirectory);

            // 提前检查参数，避免无效版本选项留下输出文件。
            ReplayPacketCatalog.Classify(0, 0, 0, profile);

            // 同一个只读句柄负责摘要和解析，导出期间不允许文件被写入或替换。
            using (var stream = new FileStream(input, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                string hash;

                using (var sha = SHA256.Create())
                    hash = Hex(sha.ComputeHash(stream));

                stream.Position = 0;

                using (var reader = new ReplayReader(stream, true))
                {
                    Directory.CreateDirectory(output);
                    var result = new ReplayInspectionResult
                    {
                        OutputDirectory = output,
                        Sha256 = hash
                    };
                    var groups = new Dictionary<string, PacketGroup>();
                    var classifications = new Dictionary<ReplayPacketConfidence, long>();
                    var objects = new HashSet<uint>();
                    var chapterBoundaries = new HashSet<uint>();
                    var chapterOffsets = new HashSet<uint>(reader.Chapters.Select(c => c.Offset));
                    uint previousMs = 0;
                    long backwards = 0;
                    var files = new[]
                    {
                        "packets.csv",
                        "opcodes.csv",
                        "chapters.csv",
                        "summary.md"
                    };

                    try
                    {
                        using (var writer = NewWriter(Path.Combine(output, "packets.csv.partial")))
                        {
                            Csv(writer, "No.", "File offset", "Time (ms)", "Time", "Object ID", "opcode", "Payload bytes", "Type", "Confidence", "Candidates", "Evidence", "First 32 payload bytes");

                            foreach (var packet in reader.ReadPackets())
                            {
                                var key = packet.Opcode.ToString("X4", Culture) + "/" + packet.Payload.Length.ToString(Culture);

                                if (!groups.TryGetValue(key, out var group))
                                {
                                    group = new PacketGroup
                                    {
                                        Opcode = packet.Opcode,
                                        Length = packet.Payload.Length,
                                        FirstMs = packet.TimestampMs,
                                        Classification = ReplayPacketCatalog.Classify(reader.Header.GameVersion, packet.Opcode, packet.Payload.Length, profile)
                                    };
                                    groups.Add(key, group);
                                }

                                group.Count++;
                                group.LastMs = packet.TimestampMs;
                                var classification = group.Classification;
                                classifications.TryGetValue(classification.Confidence, out var classifiedCount);
                                classifications[classification.Confidence] = classifiedCount + 1;

                                if (result.PacketCount != 0 && packet.TimestampMs < previousMs)
                                    backwards++;

                                previousMs = packet.TimestampMs;
                                result.LastTimestampMs = packet.TimestampMs;
                                result.MaxTimestampMs = Math.Max(result.MaxTimestampMs, packet.TimestampMs);
                                result.PacketCount++;
                                objects.Add(packet.ObjectId);
                                var relativeOffset = packet.Offset - reader.DataOffset;

                                if (relativeOffset <= uint.MaxValue && chapterOffsets.Contains((uint)relativeOffset))
                                    chapterBoundaries.Add((uint)relativeOffset);

                                Csv(writer, packet.Index, "0x" + packet.Offset.ToString("X", Culture), packet.TimestampMs,
                                    FormatTime(packet.TimestampMs), "0x" + packet.ObjectId.ToString("X8", Culture),
                                    "0x" + packet.Opcode.ToString("X4", Culture), packet.Payload.Length,
                                    classification.Name ?? "", ConfidenceText(classification.Confidence),
                                    string.Join(" / ", classification.Candidates),
                                    string.IsNullOrEmpty(classification.Profile) ? "No version set; see the opcode summary" : classification.Profile + "; see the opcode summary",
                                    Hex(packet.Payload, Math.Min(32, packet.Payload.Length)));
                            }
                        }

                        result.OpcodeCount = groups.Values.Select(g => g.Opcode).Distinct().Count();

                        using (var writer = NewWriter(Path.Combine(output, "opcodes.csv.partial")))
                        {
                            Csv(writer, "opcode", "Payload bytes", "Count", "First time", "Last time", "Type", "Confidence", "Candidates", "Evidence", "Source");

                            foreach (var group in groups.Values.OrderByDescending(g => g.Count).ThenBy(g => g.Opcode).ThenBy(g => g.Length))
                                Csv(writer, "0x" + group.Opcode.ToString("X4", Culture), group.Length, group.Count,
                                    FormatTime(group.FirstMs), FormatTime(group.LastMs), group.Classification.Name ?? "",
                                    ConfidenceText(group.Classification.Confidence), string.Join(" / ", group.Classification.Candidates),
                                    group.Classification.Evidence, group.Classification.SourceUrl);
                        }

                        using (var writer = NewWriter(Path.Combine(output, "chapters.csv.partial")))
                        {
                            Csv(writer, "Chapter", "Raw type", "Stream offset", "Time (ms)", "Time", "Points to a record start");

                            foreach (var chapter in reader.Chapters)
                                Csv(writer, chapter.Index, chapter.Type, "0x" + chapter.Offset.ToString("X", Culture),
                                    chapter.TimestampMs, FormatTime(chapter.TimestampMs), chapterBoundaries.Contains(chapter.Offset) ? "yes" : "no");
                        }

                        WriteSummary(Path.Combine(output, "summary.md.partial"), input, reader, result, profile,
                            groups.Values.ToArray(), classifications, objects.Count, backwards, chapterBoundaries);

                        // 只有整个包流验证结束，才发布没有 partial 后缀的清单。
                        foreach (var file in files)
                            File.Move(Path.Combine(output, file + ".partial"), Path.Combine(output, file));

                        return result;
                    }
                    catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ArgumentException || ex is UnauthorizedAccessException)
                    {
                        throw new IOException("Could not write the replay list. The .partial files in the folder are not complete: " + output + ". " + ex.Message, ex);
                    }
                }
            }
        }

        private static void WriteSummary(string path, string input, ReplayReader reader, ReplayInspectionResult result,
            string profile, PacketGroup[] groups, Dictionary<ReplayPacketConfidence, long> classifications,
            int objectCount, long backwards, HashSet<uint> chapterBoundaries)
        {
            using (var writer = NewWriter(path))
            {
                var header = reader.Header;
                writer.WriteLine("# Replay network packets\n");
                writer.WriteLine("- Input: `" + Path.GetFileName(input) + "`");
                writer.WriteLine("- SHA-256: `" + result.Sha256 + "`");
                writer.WriteLine("- File size: " + reader.Length.ToString(Culture) + " bytes; data starts at: `0x" + reader.DataOffset.ToString("X", Culture) + "`");
                writer.WriteLine("- Replay format: " + header.FormatVersion + "; internal build: `0x" + header.GameVersion.ToString("X8", Culture) + "` (" + header.GameVersion + ")");
                writer.WriteLine("- Recorded: " + header.TimestampUtc.ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM-dd HH:mm:ss zzz", Culture));
                writer.WriteLine("- Duty condition ID: " + header.ContentFinderConditionId);
                writer.WriteLine("- Records: " + result.PacketCount + "; opcodes: " + result.OpcodeCount + "; opcode / length pairs: " + groups.Length + "; object IDs: " + objectCount + "");
                writer.WriteLine("- Highest stream time: " + FormatTime(result.MaxTimestampMs) + "; last record time: " + FormatTime(result.LastTimestampMs));
                writer.WriteLine("- Total / shown duration in the header: " + header.DeclaredDurationMs + " / " + header.DisplayedDurationMs + " ms; declared data length: " + header.DeclaredDataLength);
                writer.WriteLine("- Chapters: " + reader.Chapters.Count + "; time jumps back: " + backwards + " (file order is kept)");
                writer.WriteLine("- Opcode version option: " + (string.IsNullOrEmpty(profile) ? "not set, only candidates are listed" : profile + " (set by hand, not checked against the internal build of the replay)"));
                writer.WriteLine();

                if (header.DeclaredDataLength == 0 || header.DeclaredDurationMs == 0)
                    writer.WriteLine("A length or duration in the header is zero, so the recording may not have been closed properly. The real end of the file was used, so zeros in the header do not mean there was no combat. The stream was read to the end of the file.\n");

                if (header.DeclaredDataLength != 0 && header.DeclaredDataLength != reader.Length - reader.DataOffset)
                    writer.WriteLine("The data length in the header differs from the real stream length. All records were kept and nothing was cut off.\n");

                if (reader.Chapters.Any(c => !chapterBoundaries.Contains(c.Offset)))
                    writer.WriteLine("Some chapters do not point to a valid record start, see chapters.csv. Do not use those chapters to jump.\n");

                writer.WriteLine("## Results\n");

                foreach (var item in classifications.OrderBy(p => p.Key))
                    writer.WriteLine("- " + ConfidenceText(item.Key) + ": " + item.Value + "");

                writer.WriteLine("\nMatches with the version table still depend on the chosen version. The same length alone does not confirm a type. Unknown packets and length conflicts keep their raw opcode, offset and payload preview, and never become sim actions.\n");
                writer.WriteLine("## Packet types\n");
                writer.WriteLine("| opcode | Payload bytes | Count | Type or candidates | Evidence | First | Last |\n| --- | ---: | ---: | --- | --- | --- | --- |");

                foreach (var group in groups.OrderByDescending(g => g.Count).ThenBy(g => g.Opcode).ThenBy(g => g.Length))
                    writer.WriteLine("| 0x" + group.Opcode.ToString("X4", Culture) + " | " + group.Length + " | " + group.Count + " | " +
                        (string.IsNullOrEmpty(group.Classification.Name) ? string.Join(" / ", group.Classification.Candidates) : group.Classification.Name).Replace("|", "\\|") + " | " +
                        ConfidenceText(group.Classification.Confidence) + " | " + FormatTime(group.FirstMs) + " | " + FormatTime(group.LastMs) + " |");

                writer.WriteLine("\n## Building a timeline from this\n");
                writer.WriteLine("This step only lists packets, it does not play the replay. The next step has to read entity lifetimes, positions and headings, casts and action results, ActorControl sub-events, and Director and arena effects from confirmed packet layouts, and then map the raw entity IDs to sim entities.\n");
                writer.WriteLine("DirectorUpdate can be a subcategory of ActorControlSelf, and there are separate Director packets too, so check the subcategory and parameters instead of only the opcode name. ActionEffect holds animation, target and result data together, so replaying the visuals and simulating the damage have to be separated later. Starting states, status effects and arena objects may be needed to rebuild a mechanic too.\n");
                writer.WriteLine("- [All packets](packets.csv): in file order, with time, object, opcode, length, evidence and the first 32 payload bytes.\n- [Opcode summary](opcodes.csv): counts by opcode and length, with source links.\n- [Chapters](chapters.csv): raw chapter types with an offset check.\n");
                writer.WriteLine("Struct reference: [Hypostasis FFXIVReplay](https://github.com/UnknownX7/Hypostasis/blob/c230760c7bbc85a6e37b8477012dcd92ab700dc7/Game/Structures/FFXIVReplay.cs). Opcode sources and evidence are in the summary. The original file was only opened for reading and was not uploaded or changed.");
            }
        }

        private static string ConfidenceText(ReplayPacketConfidence confidence)
        {
            switch (confidence)
            {
                case ReplayPacketConfidence.LengthCandidate:
                    return "Length only";
                case ReplayPacketConfidence.OpcodeCandidate:
                    return "Opcode candidate, no version set";
                case ReplayPacketConfidence.SelectedProfileCandidate:
                    return "Candidate for the set version, length not checked";
                case ReplayPacketConfidence.SelectedProfileMatch:
                    return "Opcode and length match the set version";
                case ReplayPacketConfidence.LengthConflict:
                    return "Version table and length disagree";
                case ReplayPacketConfidence.RecordMarker:
                    return "Extra replay record";
                default:
                    return "Unknown";
            }
        }

        private static StreamWriter NewWriter(string path) => new StreamWriter(path, false, new UTF8Encoding(true));

        private static void Csv(TextWriter writer, params object[] values)
        {
            // 所有字段均加引号，避免多候选、说明和路径中的分隔符破坏列结构。
            writer.WriteLine(string.Join(",", values.Select(value => "\"" + Convert.ToString(value, Culture).Replace("\"", "\"\"") + "\"")));
        }

        private static string Hex(byte[] bytes, int count = -1)
            => bytes.Length == 0 || count == 0 ? "" : BitConverter.ToString(bytes, 0, count < 0 ? bytes.Length : count).Replace("-", "");

        private static string FormatTime(uint ms)
            => string.Format(Culture, "{0:D2}:{1:D2}:{2:D2}.{3:D3}", ms / 3600000, ms / 60000 % 60, ms / 1000 % 60, ms % 1000);
    }

    public sealed class ReplayInspectionResult
    {
        public string OutputDirectory { get; internal set; }
        public string Sha256 { get; internal set; }
        public long PacketCount { get; internal set; }
        public int OpcodeCount { get; internal set; }
        public uint MaxTimestampMs { get; internal set; }
        public uint LastTimestampMs { get; internal set; }
    }
}
