using NMF.AnyText.PrettyPrinting;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;

namespace NMF.AnyText.Rules
{
    /// <summary>
    /// Denotes the application of a rule
    /// </summary>
    [DebuggerDisplay("{Description}")]
    public abstract class RuleApplication
    {
        private List<DiagnosticItem> _diagnosticItems;
        private MemoColumn _column;

        internal void CopyPosition(RuleApplication other)
        {
            _column = other._column;
        }

        /// <summary>
        /// Gets the child rule applications
        /// </summary>
        public virtual IEnumerable<RuleApplication> Children => Enumerable.Empty<RuleApplication>();

        /// <summary>
        /// Gets the debugger description for this rule application
        /// </summary>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public string Description => $"{(IsPositive ? "Successful" : "Failed")} application of {Rule} at {CurrentPosition} ({GetValue(null)})";

        /// <summary>
        /// Creates a new instance
        /// </summary>
        /// <param name="rule">the rule that was matched</param>
        /// <param name="length">the length of the rule application</param>
        /// <param name="examinedTo">the amount of text that was analyzed to come to the conclusion of this rule application</param>
        /// <exception cref="InvalidOperationException">thrown if the length is negative</exception>
        protected RuleApplication(Rule rule, ParsePositionDelta length, ParsePositionDelta examinedTo)
        {
            if (length.Line < 0 || length.Col < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(length), "length must not be negative");
            }

            Rule = rule;
            Length = length;
            ExaminedTo = ParsePositionDelta.Larger(length, examinedTo);
        }

        internal RuleApplication SetRecovered(bool value)
        {
            IsRecovered = value;
            return this;
        }

        /// <summary>
        /// Determines whether this rule application contains a recovery
        /// </summary>
        public bool IsRecovered { get; protected set; }

        /// <summary>
        /// True, if the rule application was successful, otherwise false
        /// </summary>
        public virtual bool IsPositive => true;

        /// <summary>
        /// Gets the element that denotes the context for this rule application
        /// </summary>
        public virtual object ContextElement => Parent?.ContextElement;

        /// <summary>
        /// Gets the semantic element of the rule application
        /// </summary>
        public virtual object SemanticElement => null;

        internal void AddDiagnosticItem(DiagnosticItem diagnosticItem)
        {
            if (_diagnosticItems == null)
            {
                _diagnosticItems = new List<DiagnosticItem>();
            }
            _diagnosticItems.Add(diagnosticItem);
        }

        internal bool RemoveDiagnosticItem(DiagnosticItem diagnosticItem)
        {
            return _diagnosticItems != null && _diagnosticItems.Remove(diagnosticItem);
        }

        /// <summary>
        /// Gets a collection of diagnostic items related to this rule application
        /// </summary>
        public IEnumerable<DiagnosticItem> DiagnosticItems => _diagnosticItems ?? Enumerable.Empty<DiagnosticItem>();

        /// <summary>
        /// Gets the child rule application at the given position
        /// </summary>
        /// <param name="position">The position</param>
        /// <param name="rule">The expected rule of the child</param>
        /// <returns>The child at the given position or null</returns>
        public virtual RuleApplication FindChildAt(ParsePosition position, Rule rule) => null;

        /// <summary>
        /// Validates the rule semantically
        /// </summary>
        /// <param name="context">the parse context in which the rule is validated</param>
        public virtual void Validate(ParseContext context) { }

        /// <summary>
        /// Tries to recover the given rule application
        /// </summary>
        /// <param name="currentRoot">the current root rule application</param>
        /// <param name="context">the parse context in which a recovery is attempted</param>
        /// <param name="position">the parse position after recovery</param>
        /// <returns>the recovered rule application</returns>
        public virtual RuleApplication Recover(RuleApplication currentRoot, ParseContext context, out ParsePosition position)
        {
            position = CurrentPosition;
            return this;
        }

        internal virtual IEnumerable<CompletionEntry> SuggestCompletions(ParsePosition position, ParsePosition endPosition, string fragment, ParseContext context, ParsePosition nextTokenPosition) => Rule.SuggestCompletions(context, this, fragment, position, endPosition);

        /// <summary>
        /// Gets the parsed newPosition under the given context
        /// </summary>
        /// <param name="context">the parse context</param>
        /// <returns>the parsed newPosition</returns>
        public abstract object GetValue(ParseContext context);

        internal virtual void AddDocumentSymbols(ParseContext context, ICollection<DocumentSymbol> result)
        {
            if (Rule.SymbolKind == SymbolKind.Null) return;
            AddDocumentSymbol(context, result, null);
        }

        /// <summary>
        /// Adds a document symbol to a list
        /// </summary>
        /// <param name="context">the parse context</param>
        /// <param name="result">the list to add the document symbol to</param>
        /// <param name="children">the children symbols of the document symbol</param>
        public virtual void AddDocumentSymbol(ParseContext context, ICollection<DocumentSymbol> result, IEnumerable<DocumentSymbol> children)
        {
            var identifier = GetIdentifier();
            if (identifier != null)
            {
                result.Add(new DocumentSymbol()
                {
                    Name = (string)identifier.GetValue(context),
                    Detail = null,
                    Kind = Rule.SymbolKind,
                    Tags = Rule.SymbolTags(this),
                    Range = new ParseRange(CurrentPosition, CurrentPosition + Length),
                    SelectionRange = new ParseRange(identifier.CurrentPosition, identifier.CurrentPosition + identifier.Length),
                    Children = children != null && children.Any() ? children : null
                });
            }
        }

        /// <summary>
        /// Gets the folding ranges present in the rule application
        /// </summary>
        /// <param name="result">The IEnumerable to hold the folding ranges</param>
        internal virtual void AddFoldingRanges(ICollection<FoldingRange> result)
        {
            if (Comments != null)
            {
                AddCommentFoldingRanges(result);
            }
        }

        private void AddCommentFoldingRanges(ICollection<FoldingRange> result)
        {
            for (var i = 0; i < Comments.Count; i++)
            {
                var commentRuleApplication = Comments[i];

                RuleApplication endCommentRuleApplication;
                do
                {
                    endCommentRuleApplication = Comments[i++];
                }
                while (endCommentRuleApplication.CurrentPosition.Col == commentRuleApplication.CurrentPosition.Col && i < Comments.Count);

                if (commentRuleApplication.CurrentPosition.Line == endCommentRuleApplication.CurrentPosition.Line + endCommentRuleApplication.Length.Line) continue;

                var commentsFoldingRange = new FoldingRange()
                {
                    StartLine = (uint)commentRuleApplication.CurrentPosition.Line,
                    StartCharacter = (uint)commentRuleApplication.CurrentPosition.Col,
                    EndLine = (uint)(endCommentRuleApplication.CurrentPosition.Line + endCommentRuleApplication.Length.Line),
                    EndCharacter = (uint)(endCommentRuleApplication.CurrentPosition.Col + endCommentRuleApplication.Length.Col),
                    Kind = "comment"
                };

                result.Add(commentsFoldingRange);
            }
        }

        /// <summary>
        /// Gets the first reference or definition rule in the upward parse tree starting from this rule application
        /// </summary>
        /// <returns>The rule application of the reference or definition rule</returns>
        public RuleApplication GetFirstReferenceOrDefinition()
        {
            if (Rule.IsReference || Rule.IsDefinition)
            {
                return this;
            }
            return Parent?.GetFirstReferenceOrDefinition() ?? null;
        }

        /// <summary>
        /// Gets the first contained rule application that represents an identifier
        /// </summary>
        /// <returns>The rule application for the literal rule representing the identifier</returns>
        public virtual RuleApplication GetIdentifier()
        {
            if (Rule.IsIdentifier)
            {
                return this;
            }
            return null;
        }

        /// <summary>
        /// Replaces the given child rule application with the given new child
        /// </summary>
        /// <param name="childApplication">the child rule application</param>
        /// <param name="newChild">a new child</param>
        /// <param name="context">the context in which the child is replaced</param>
        public virtual void ReplaceChild(RuleApplication childApplication, RuleApplication newChild, ParseContext context)
        {
            throw new InvalidOperationException("Cannot swap child rule application");
        }

        internal void AddToColumn(MemoColumn column)
        {
            column.Applications[Rule] = this;
            _column = column;
        }

        internal void SetColumn(MemoColumn column)
        {
            _column = column;
        }

        internal void ReplaceWith(RuleApplication replace)
        {
            if (_column != null)
            {
                if (replace.IsRecovered)
                {
                    replace._column = _column;
                }
                else
                {
                    replace.RemoveFromColumn();
                    replace.AddToColumn(_column);
                }
            }
        }

        internal void RemoveFromColumn()
        {
            if (_column != null && _column.Applications.TryGetValue(Rule, out var appForRule) && appForRule == this)
            {
                _column.Applications.Remove(Rule);
            }
        }

        internal MemoColumn Column => _column;

        /// <summary>
        /// The rule that was matched
        /// </summary>
        public Rule Rule { get; }

        /// <summary>
        /// Gets a collection of comments for this rule application
        /// </summary>
        public List<RuleApplication> Comments { get; internal set; }

        /// <summary>
        /// the length of the rule application
        /// </summary>
        public ParsePositionDelta Length { get; protected set; }

        /// <summary>
        /// the amount of text that was analyzed to come to the conclusion of this rule application
        /// </summary>
        public ParsePositionDelta ExaminedTo { get; protected set; } 

        /// <summary>
        /// the amount of characters that influence the current rule application
        /// </summary>
        /// <remarks>for positive rule applications, this is the length, for negative rule applications it is the examination length</remarks>
        public ParsePositionDelta ScopeLength => IsPositive ? Length : ExaminedTo;

        /// <summary>
        /// Gets the length to what the parsing has been successful
        /// </summary>
        public virtual ParsePositionDelta SuccessfulLength => Length;

        /// <summary>
        /// True, if the rule application is part of the current parse tree
        /// </summary>
        public bool IsActive { get; private set; }

        /// <summary>
        /// True, if the rule application is currently active in the memoization table, otherwise false
        /// </summary>
        public bool IsMemoized => _column != null && _column.Applications.TryGetValue(Rule, out var memoized) && memoized == this;

        /// <summary>
        /// Gets the last position of this rule application
        /// </summary>
        public ParsePosition CurrentPosition
        {
            get => _column != null ? new ParsePosition(_column.Line.LineNo, _column.Column) : default;
        }

        internal MemoLine Line => _column?.Line;

        internal virtual void AddInlayEntries(ParseRange range, List<InlayEntry> inlayEntries, ParseContext context)
        {
            CheckForInlayEntry(range, inlayEntries, context);
        }

        internal void CheckForInlayEntry(ParseRange range, List<InlayEntry> inlayEntries, ParseContext context)
        {
            if (CurrentPosition.Line >= range.Start.Line && this.CurrentPosition.Line <= range.End.Line && Rule != null)
            {
                var inlayText = Rule.GetInlayHintText(this, context);
                if (inlayText != null)
                {
                    inlayText.RuleApplication = this;
                    inlayEntries.Add(inlayText);
                }
            }
        }

        /// <summary>
        /// Activates the rule application, i.e. marks it as part of the current parse tree
        /// </summary>
        /// <param name="context">the context in which the parse tree exists</param>
        /// <param name="initial">flag to indicate whether the activation is part of the initial parse</param>
        public virtual void Activate(ParseContext context, bool initial)
        {
            if (!IsActive)
            {
                IsActive = true;
                Rule.OnActivate(this, context, initial);
            }
        }

        /// <summary>
        /// Deactivates the rule application, i.e. unmarks it as part of the parse tree
        /// </summary>
        /// <param name="context">the context in which the parse tree exists</param>
        public virtual void Deactivate(ParseContext context)
        {
            if (IsActive)
            {
                IsActive = false;
                Rule.OnDeactivate(this, context);
            }
        }

        /// <summary>
        /// Calculates an insertion index
        /// </summary>
        /// <param name="ruleApplication">the rule application for which to calculate the index</param>
        /// <returns>an index or -1, if no index could be found</returns>
        public virtual int CalculateIndex(RuleApplication ruleApplication)
        {
            if (Parent == null)
            {
                return -1;
            }
            return Parent.CalculateIndex(this);
        }

        /// <summary>
        /// Calculates an insertion index
        /// </summary>
        /// <param name="ruleApplication">the rule application for which to calculate the index</param>
        /// <param name="ruleStack">a rule stack that needs to match</param>
        /// <returns>an index or -1, if no index could be found</returns>
        public virtual int CalculateIndex(RuleApplication ruleApplication, Stack<Rule> ruleStack)
        {
            if (Parent == null)
            {
                return -1;
            }
            ruleStack.Push(Rule);
            return Parent.CalculateIndex(this, ruleStack);
        }

        /// <summary>
        /// Determines whether the rule application contains a tree of the given rule stack
        /// </summary>
        /// <param name="ruleStack">a collection of rules</param>
        /// <returns>true, if the application contains a tree of the given rule stack, otherwise false</returns>
        public virtual bool IsStack(Stack<Rule> ruleStack) => false;

        /// <summary>
        /// Gets the parent rule application in the parse tree
        /// </summary>
        public RuleApplication Parent { get; private set; }

        internal void ChangeParent(RuleApplication newParent, ParseContext context)
        {
            if (Parent != newParent)
            {
                var oldParent = Parent;
                var oldContext = Parent?.ContextElement;
                Parent = newParent;
                if (newParent?.ContextElement != oldContext && oldContext != null)
                {
                    OnContextChange(oldContext, newParent?.ContextElement, context);
                }
            }
        }

        internal RuleApplication Essential() => Rule.GetEssentialInnerRuleApplication(this);

        /// <summary>
        /// Gets a collection of parse errors represented by this rule application
        /// </summary>
        /// <param name="context">the parse context in which the parse errors are requested</param>
        public virtual void AddParseErrors(ParseContext context) { }

        /// <summary>
        /// Calculates the code lenses matching the given predicate
        /// </summary>
        /// <param name="predicate">A predicate to filter code lenses or null</param>
        /// <returns>A collection of code lenses</returns>
        public ICollection<CodeLensApplication> CodeLenses(Predicate<CodeLensApplication> predicate = null)
        {
            var list = new List<CodeLensApplication>();
            AddCodeLenses(list);
            return list;
        }
        
        internal virtual void AddCodeLenses(ICollection<CodeLensApplication> codeLenses, Predicate<RuleApplication> predicate = null)
        {
            predicate ??= _ => true;
            
            if (Rule.SupportedCodeLenses.Any() && predicate.Invoke(this))
            {
                var ruleCodeLenses = Rule.SupportedCodeLenses.Select(a => new CodeLensApplication(a, this, null));
                foreach (var codeLens in ruleCodeLenses)
                {
                    codeLenses.Add(codeLens);
                }
            }
        }
        
        /// <summary>
        /// Gets called when the newPosition of the given rule application changes
        /// </summary>
        /// <param name="changedChild">the changed rule application (either this or a child in the parse tree)</param>
        /// <param name="oldValueApplication">the rule application with the old value</param>
        /// <param name="context">the parse context</param>
        protected internal virtual void OnValueChange(RuleApplication changedChild, ParseContext context, RuleApplication oldValueApplication)
        {
            if (!Rule.OnValueChange(this, context, oldValueApplication))
            {
                Parent?.OnValueChange(this, context, oldValueApplication);
            }
        }

        /// <summary>
        /// Gets called when the context of this rule application changes
        /// </summary>
        /// <param name="oldContext">the old context element</param>
        /// <param name="newContext">the new context element</param>
        /// <param name="context">the parse context</param>
        protected internal virtual void OnContextChange(object oldContext, object newContext, ParseContext context)
        {
        }

        /// <summary>
        /// Applies the structure of the current rule application to the given other rule application
        /// </summary>
        /// <param name="other">the rule application to which the rule should be applied</param>
        /// <param name="context">the parse context</param>
        /// <returns>the merged rule application</returns>
        public abstract RuleApplication ApplyTo(RuleApplication other, ParseContext context);

        /// <summary>
        /// Gets the literal at the given position
        /// </summary>
        /// <param name="position">the position</param>
        /// <param name="onlyActive">whether to only return an active rule application (default: false)</param>
        /// <returns>the literal rule application or null, if there is no literal there</returns>
        public abstract RuleApplication GetLiteralAt(ParsePosition position, bool onlyActive = false);

        /// <summary>
        /// Iterate over all literals
        /// </summary>
        /// <param name="action">the action that should be performed for all literals</param>
        public void IterateLiterals(Action<LiteralRuleApplication> action) => IterateLiterals(action, true);

        /// <summary>
        /// Iterate over all literals
        /// </summary>
        /// <param name="action">the action that should be performed for all literals</param>
        /// <param name="includeFailures">true, if failed rule applications should be considered, otherwise false</param>
        public abstract void IterateLiterals(Action<LiteralRuleApplication> action, bool includeFailures);

        /// <summary>
        /// Iterate over all literals
        /// </summary>
        /// <param name="action">the action that should be performed for all literals</param>
        public bool IterateLiterals(Func<LiteralRuleApplication, bool> action) => IterateLiterals(action, true);

        /// <summary>
        /// Iterate over all literals
        /// </summary>
        /// <param name="action">the action that should be performed for all literals</param>
        /// <param name="includeFailures">true, if failed rule applications should be considered, otherwise false</param>
        public abstract bool IterateLiterals(Func<LiteralRuleApplication, bool> action, bool includeFailures);

        /// <summary>
        /// Iterate over all literals
        /// </summary>
        /// <param name="action">the action that should be performed for all literals</param>
        /// <param name="from">the inclusive position from which the literals should be iterated</param>
        public bool IterateLiterals(Func<LiteralRuleApplication, bool> action, ParsePosition from) => IterateLiterals(action, from, true);

        /// <summary>
        /// Iterate over all literals
        /// </summary>
        /// <param name="action">the action that should be performed for all literals</param>
        /// <param name="from">the inclusive position from which the literals should be iterated</param>
        /// <param name="includeFailures">true, if failed rule applications should be considered, otherwise false</param>
        public abstract bool IterateLiterals(Func<LiteralRuleApplication, bool> action, ParsePosition from, bool includeFailures);

        /// <summary>
        /// Iterate over all literals
        /// </summary>
        /// <param name="action">the action that should be performed for all literals</param>
        /// <param name="from">the inclusive position from which the literals should be iterated</param>
        /// <param name="to">the inclusive position to which the literals should be iterated</param>
        public void IterateLiterals(Action<LiteralRuleApplication> action, ParsePosition from, ParsePosition to) => IterateLiterals(action, true);

        /// <summary>
        /// Iterate over all literals
        /// </summary>
        /// <param name="action">the action that should be performed for all literals</param>
        /// <param name="from">the inclusive position from which the literals should be iterated</param>
        /// <param name="to">the inclusive position to which the literals should be iterated</param>
        /// <param name="includeFailures">true, if failed rule applications should be considered, otherwise false</param>
        public abstract void IterateLiterals(Action<LiteralRuleApplication> action, ParsePosition from, ParsePosition to, bool includeFailures);

        /// <summary>
        /// Iterate over all literals
        /// </summary>
        /// <typeparam name="T">the parameter type</typeparam>
        /// <param name="action">the action that should be performed for all literals</param>
        /// <param name="parameter">the parameter</param>
        public void IterateLiterals<T>(Action<LiteralRuleApplication, T> action, T parameter) => IterateLiterals(action, parameter, true);

        /// <summary>
        /// Iterate over all literals
        /// </summary>
        /// <typeparam name="T">the parameter type</typeparam>
        /// <param name="action">the action that should be performed for all literals</param>
        /// <param name="includeFailures">true, if failed rule applications should be considered, otherwise false</param>
        /// <param name="parameter">the parameter</param>
        public abstract void IterateLiterals<T>(Action<LiteralRuleApplication, T> action, T parameter, bool includeFailures);


        /// <summary>
        /// Calculates the first literal within this rule application
        /// </summary>
        /// <returns>the first literal rule application or null</returns>
        public abstract LiteralRuleApplication GetFirstInnerLiteral();

        /// <summary>
        /// Calculates the last literal within this rule application
        /// </summary>
        /// <returns>the last literal rule application or null</returns>
        public abstract LiteralRuleApplication GetLastInnerLiteral();

        /// <summary>
        /// Writes the given rule application to the provided text writer
        /// </summary>
        /// <param name="writer">the writer to which the rule application should be written</param>
        /// <param name="context">the parse context</param>
        public abstract void Write(PrettyPrintWriter writer, ParseContext context);

        /// <summary>
        /// Writes white spaces until the next token
        /// </summary>
        /// <param name="childRuleApplication">the child rule application that was written last</param>
        /// <param name="writer">the pretty print writer to write to</param>
        /// <param name="context">the parse context</param>
        /// <returns>true, if a token was produced, otherwise false</returns>
        public abstract bool ContinueToNextToken(RuleApplication childRuleApplication, PrettyPrintWriter writer, ParseContext context);

        /// <summary>
        /// Setup the given pretty printer
        /// </summary>
        /// <param name="writer"></param>
        public void SetupPrettyPrinter(PrettyPrintWriter writer)
        {
            if (Parent != null)
            {
                Parent.SetupPrettyPrinter(writer, this);
            }
        }

        private void SetupPrettyPrinter(PrettyPrintWriter writer, RuleApplication child)
        {
            if (Parent != null)
            {
                Parent.SetupPrettyPrinter(writer, this);
            }
            Rule.SetupPrettyPrinter(writer, this, child);
        }

        internal virtual RuleApplication MigrateTo(LiteralRuleApplication literal, ParseContext context)
        {
            if (IsActive)
            {
                literal.Parent = Parent;
                Deactivate(context);
                literal.Activate(context, false);
            }
            return literal;
        }

        internal virtual RuleApplication MigrateTo(MultiRuleApplication multiRule, ParseContext context)
        {
            if (IsActive)
            {
                multiRule.Parent = Parent;
                Deactivate(context);
                multiRule.Activate(context, false);
            }
            return multiRule;
        }

        internal virtual RuleApplication MigrateTo(SingleRuleApplication singleRule, ParseContext context)
        {
            if (IsActive)
            {
                singleRule.Parent = Parent;
                Deactivate(context);
                singleRule.Activate(context, false);
            }
            return singleRule;
        }
    }
}
