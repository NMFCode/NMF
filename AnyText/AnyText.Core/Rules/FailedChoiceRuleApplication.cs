using NMF.AnyText.PrettyPrinting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;

namespace NMF.AnyText.Rules
{
    internal class FailedChoiceRuleApplication : RuleApplication
    {
        private List<RuleApplication> _innerFailures;
        private ParsePositionDelta _successfulLength;

        public FailedChoiceRuleApplication(Rule rule, IEnumerable<RuleApplication> inner, ParsePositionDelta length, ParsePositionDelta examinedTo) : base(rule, length, examinedTo)
        {
            _innerFailures = new List<RuleApplication>(inner);
            _successfulLength = _innerFailures.Max(app => app.SuccessfulLength);
            foreach (var innerFail in _innerFailures)
            {
                innerFail.ChangeParent(this, null);
            }
        }

        internal override IEnumerable<CompletionEntry> SuggestCompletions(ParsePosition position, ParsePosition endPosition, string fragment, ParseContext context, ParsePosition nextTokenPosition)
        {
            var suggestions = base.SuggestCompletions(position, endPosition, fragment, context, nextTokenPosition);
            foreach (var inner in _innerFailures)
            {
                if (inner.CurrentPosition >= nextTokenPosition)
                {
                    break;
                }
                if (inner.CurrentPosition + inner.ScopeLength >= position)
                {
                    suggestions = suggestions.NullsafeConcat(inner.SuggestCompletions(position, endPosition, fragment, context, nextTokenPosition));
                }
            }
            return suggestions;
        }

        public override RuleApplication Recover(RuleApplication currentRoot, ParseContext context, out ParsePosition position)
        {
            if (Rule is ChoiceRule choice)
            {
                foreach (var fail in _innerFailures.OrderByDescending(f => f.ExaminedTo))
                {
                    var recovery = fail.Recover(currentRoot, context, out position);
                    if (recovery.IsPositive)
                    {
                        var recovered = choice.CreateRuleApplication(recovery, ParsePositionDelta.Larger(ExaminedTo, recovery.ExaminedTo)).SetRecovered(true);
                        ReplaceWith(recovered);
                        return recovered;
                    }
                }
            }
            position = CurrentPosition;
            return this;
        }

        /// <inheritdoc />
        public override bool IsPositive => false;

        /// <inheritdoc />
        public override RuleApplication ApplyTo(RuleApplication other, ParseContext context)
        {
            if (other is FailedChoiceRuleApplication inn)
            {
                _innerFailures = inn._innerFailures;
                _successfulLength = inn._successfulLength;
            }
            other.ReplaceWith(this);
            return this;
        }

        public override void AddParseErrors(ParseContext context)
        {
            var maxExamined = _innerFailures.Max(f => f.SuccessfulLength);
            foreach (var fail in _innerFailures.Where(f => f.SuccessfulLength == maxExamined))
            {
                fail.AddParseErrors(context);
            }
        }

        public override object GetValue(ParseContext context)
        {
            return null;
        }

        private RuleApplication GetRuleApplicationWithFarestExaminationLength()
        {
            return _innerFailures.Aggregate(default(RuleApplication), (acc, r) => acc == null || r.ExaminedTo > acc.ExaminedTo ? r : acc);
        }

        public override void IterateLiterals(Action<LiteralRuleApplication> action, bool includeFailures)
        {
            if (includeFailures)
            {
                GetRuleApplicationWithFarestExaminationLength()?.IterateLiterals(action, true);
            }
        }

        public override void IterateLiterals<T>(Action<LiteralRuleApplication, T> action, T parameter, bool includeFailures)
        {
            if (includeFailures)
            {
                GetRuleApplicationWithFarestExaminationLength().IterateLiterals(action, parameter, true);
            }
        }

        public override void IterateLiterals(Action<LiteralRuleApplication> action, ParsePosition from, ParsePosition to, bool includeFailures)
        {
            if (includeFailures)
            {
                GetRuleApplicationWithFarestExaminationLength().IterateLiterals(action, from, to, true);
            }
        }

        public override bool IterateLiterals(Func<LiteralRuleApplication, bool> action, bool includeFailures)
        {
            if (includeFailures)
            {
                var farest = GetRuleApplicationWithFarestExaminationLength();
                if (farest != null) return farest.IterateLiterals(action, true);
            }
            return true;
        }

        public override bool IterateLiterals(Func<LiteralRuleApplication, bool> action, ParsePosition from, bool includeFailures)
        {
            if (includeFailures)
            {
                var farest = GetRuleApplicationWithFarestExaminationLength();
                if (farest != null) return farest.IterateLiterals(action, from, true);
            }
            return true;
        }

        public override void Write(PrettyPrintWriter writer, ParseContext context)
        {
        }

        public override bool ContinueToNextToken(RuleApplication childRuleApplication, PrettyPrintWriter writer, ParseContext context)
        {
            return false;
        }

        public override RuleApplication GetLiteralAt(ParsePosition position, bool onlyActive = false)
        {
            return GetRuleApplicationWithFarestExaminationLength()?.GetLiteralAt(position, onlyActive);
        }

        public override LiteralRuleApplication GetFirstInnerLiteral()
        {
            return null;
        }

        public override LiteralRuleApplication GetLastInnerLiteral()
        {
            return null;
        }

        public override ParsePositionDelta SuccessfulLength => _successfulLength;
    }
}
