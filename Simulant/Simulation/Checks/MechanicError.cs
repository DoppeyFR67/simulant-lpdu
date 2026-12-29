using System;
using System.Collections.Generic;
using System.Linq;

namespace Simulant.Simulation.Checks
{
    /// <summary>一次失误的名单对比与描述。只组织诊断，不改变判定、发送日志或决定是否中断。</summary>
    public sealed class MechanicError
    {
        private readonly bool _isBait;
        private readonly bool _isBoundary;
        private bool _hasAttribution;
        private string _selfHint;
        private string _detail;

        public string Description { get; }
        public string Reason { get; }
        /// <summary>规则类错误可以没有指定名单；空名单则明确表示不应有人参与。</summary>
        public IReadOnlyList<int> Expected { get; }
        public IReadOnlyList<int> Actual { get; }
        public IReadOnlyList<int> Missing { get; }
        public IReadOnlyList<int> Extra { get; }
        public int? Source { get; }
        public int? ExpectedTarget { get; }
        public int? ActualTarget { get; }
        /// <summary>画叉对象，默认留空。只有机制明确确认个人处理条件未满足后，才通过 WithAttribution 指定。</summary>
        public IReadOnlyList<int> Offenders { get; private set; } = Array.AsReadOnly(Array.Empty<int>());

        private MechanicError(string description, IEnumerable<int> expected, IEnumerable<int> actual,
            string reason, int? source = null, bool isBait = false, int? expectedTarget = null, int? actualTarget = null,
            bool isBoundary = false)
        {
            if (string.IsNullOrWhiteSpace(description))
                throw new ArgumentException("The mechanic description cannot be empty.", nameof(description));

            if (source < 0 || expectedTarget < 0 || actualTarget < 0)
                throw new ArgumentOutOfRangeException(nameof(source), "Marker and bait slots cannot be negative.");

            Description = description.TrimEnd('：', '。', ' ');
            Reason = reason;
            Expected = expected == null ? null : Freeze(expected);
            Actual = Freeze(actual);
            Missing = Freeze(Expected == null ? Enumerable.Empty<int>() : Expected.Except(Actual));
            Extra = Freeze(Expected == null ? Enumerable.Empty<int>() : Actual.Except(Expected));
            Source = source;
            ExpectedTarget = expectedTarget;
            ActualTarget = actualTarget;
            _isBait = isBait;
            _isBoundary = isBoundary;
        }

        public static MechanicError Fixed(string description, IEnumerable<int> expected, IEnumerable<int> actual, string reason = null)
            => new MechanicError(description, expected ?? throw new ArgumentNullException(nameof(expected)), actual, reason);

        public static MechanicError Targeted(string description, IEnumerable<int> expected, IEnumerable<int> actual, int target, string reason = null)
            => new MechanicError(description, expected ?? throw new ArgumentNullException(nameof(expected)), actual, reason,
                source: target, expectedTarget: target, actualTarget: target);

        /// <summary>source 可表示扇形等机制的点名者；方括号始终标记引导目标。没有实际目标时传 null。</summary>
        public static MechanicError Bait(string description, IEnumerable<int> expected, IEnumerable<int> actual,
            int expectedTarget, int? actualTarget, int? source = null, string reason = null)
            => new MechanicError(description, expected ?? throw new ArgumentNullException(nameof(expected)), actual, reason,
                source, true, expectedTarget, actualTarget);

        /// <summary>层数、距离、方向、时机、重复受伤等规则错误；不编造应有名单或自动把受影响者当成责任人。</summary>
        public static MechanicError Rule(string description, IEnumerable<int> affected, string reason)
            => new MechanicError(description, null, affected, reason);

        /// <summary>每位进入场地危险边界的队员单独报告，不比较参与名单。</summary>
        public static MechanicError Boundary(string description, int slot)
            => new MechanicError(description, null, new[] { slot }, null, isBoundary: true)
                .WithAttribution(new[] { slot });

        /// <summary>指定队员是否漏接或额外参与。名单差异本身不判定责任。</summary>
        public bool IsMismatch(int slot) => Missing.Contains(slot) || Extra.Contains(slot);

        /// <summary>根据实际范围、状态等明确的个人处理条件指定画叉对象；不能仅凭偏离导航点或被波及归责。</summary>
        public MechanicError WithAttribution(IEnumerable<int> offenders, string selfHint = null)
        {
            Offenders = Freeze(offenders);
            _hasAttribution = true;
            _selfHint = selfHint;
            return this;
        }

        public MechanicError WithDetail(string detail)
        {
            if (!string.IsNullOrWhiteSpace(detail))
                _detail = string.IsNullOrEmpty(_detail) ? detail : _detail.TrimEnd('。', '；') + "; " + detail;

            return this;
        }

        /// <summary>按小队下标去重、排序，名字由调用方提供；日志与聊天应复用同一份输出。</summary>
        public string Format(int? selfSlot, Func<int, string> name)
        {
            if (name == null)
                throw new ArgumentNullException(nameof(name));

            if (_isBoundary)
                return name(Actual[0]) + " got hit by " + Description + ".";

            if (!_isBait && !Source.HasValue && Expected?.Count == 0)
                return Description + " hit " + Names(Actual, null, name) + ".";

            var lines = new List<string>
            {
                Description + " went wrong:"
            };

            if (Expected != null)
            {
                lines.Add($"· Should be ({Expected.Count}): " + Names(Expected, ExpectedTarget, name));
                lines.Add($"· Was ({Actual.Count}): " + Names(Actual, ActualTarget, name));

                if (Missing.Count != 0)
                    lines.Add("· Missing: " + Names(Missing, null, name));

                if (Extra.Count != 0)
                    lines.Add("· Extra: " + Names(Extra, null, name));
            }
            else
                lines.Add($"· Hit ({Actual.Count}): " + Names(Actual, null, name));

            if (_isBait && ExpectedTarget != ActualTarget)
                lines.Add($"· Bait: should be {name(ExpectedTarget.Value)}, was " + (ActualTarget.HasValue ? name(ActualTarget.Value) : "none"));
            else if (!_isBait && Source.HasValue && (!Expected.Contains(Source.Value) || !Actual.Contains(Source.Value)))
                lines.Add("· Marked: " + name(Source.Value));

            if (!string.IsNullOrWhiteSpace(Reason))
                lines.Add("· Check: " + Reason.TrimEnd('。'));

            if (!string.IsNullOrEmpty(_detail))
                lines.Add("· Note: " + _detail.TrimEnd('。'));

            lines.Add("· Likely: " + InferSelf(selfSlot));
            return string.Join("\n", lines);
        }

        private string InferSelf(int? selfSlot)
        {
            // 默认推测只用于文字提示；画叉名单必须由机制另行提供。
            if (!selfSlot.HasValue || (_hasAttribution && !Offenders.Contains(selfSlot.Value)))
                return "unknown";

            if (!string.IsNullOrWhiteSpace(_selfHint))
                return _selfHint.TrimEnd('。');

            if (_isBait && ExpectedTarget != ActualTarget)
            {
                if (ExpectedTarget == selfSlot)
                    return "you did not bait";

                if (ActualTarget == selfSlot)
                    return "you should not have baited";
            }

            if (Missing.Contains(selfSlot.Value))
                return "you were missing";

            if (Extra.Contains(selfSlot.Value))
                return "you should not have been there";

            if (_isBait && ExpectedTarget == selfSlot && ActualTarget == selfSlot)
                return "you were probably off your spot";

            if (Source == selfSlot)
                return "you were marked and in the wrong spot";

            return "unknown";
        }

        private static string Names(IReadOnlyList<int> slots, int? target, Func<int, string> name)
            => slots.Count == 0 ? "none" : string.Join(" ", slots.Select(slot => slot == target ? "[" + name(slot) + "]" : name(slot)));

        private static IReadOnlyList<int> Freeze(IEnumerable<int> slots)
        {
            if (slots == null)
                throw new ArgumentNullException(nameof(slots));

            var values = slots.Distinct().OrderBy(slot => slot).ToArray();

            if (values.Any(slot => slot < 0))
                throw new ArgumentOutOfRangeException(nameof(slots), "Player slots cannot be negative.");

            return Array.AsReadOnly(values);
        }
    }
}
