using NMF.AnyText;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Text;

namespace AnyText.Tests
{
    [TestFixture]
    public class ChangeTrackerTests
    {
        private const string TestString = "Da stand die Straße auf und schlug mir ins Gesicht.";

        [Test]
        public void ChangeTracker_WriteLineLeftToRight_SingleChange()
        {
            var tracker = new ChangeTracker();
            var input = new string[] { string.Empty };

            for (int i = 0; i < TestString.Length; i++)
            {
                var edit = new TextEdit(new ParsePosition(0, i), new ParsePosition(0, i), [TestString[i].ToString()]);
                tracker.AddEdit(edit, input);
                input = edit.Apply(input);
            }
            AssertLineAdd(tracker);
        }

        [Test]
        public void ChangeTracker_WriteLinesLeftToRight_SingleChange()
        {
            var tracker = new ChangeTracker();
            var input = new string[] { string.Empty };

            for (int i = 0; i < TestString.Length; i++)
            {
                var edit = new TextEdit(new ParsePosition(i, 0), new ParsePosition(i, 0), [TestString[i].ToString(), string.Empty]);
                tracker.AddEdit(edit, input);
                input = edit.Apply(input);
            }
            AssertLinesAdd(tracker);
        }

        [Test]
        public void ChangeTracker_WriteLineRightToLeft_SingleChange()
        {
            var tracker = new ChangeTracker();
            var input = new string[] { string.Empty };
            var last = TestString.Length - 1;

            for (int i = 0; i < TestString.Length; i++)
            {
                var edit = new TextEdit(new ParsePosition(0, 0), new ParsePosition(0, 0), [TestString[last - i].ToString()]);
                tracker.AddEdit(edit, input);
                input = edit.Apply(input);
            }
            AssertLineAdd(tracker);
        }

        [Test]
        public void ChangeTracker_WriteLinesRightToLeft_SingleChange()
        {
            var tracker = new ChangeTracker();
            var input = new string[] { string.Empty };
            var last = TestString.Length - 1;

            for (int i = 0; i < TestString.Length; i++)
            {
                var edit = new TextEdit(new ParsePosition(0, 0), new ParsePosition(0, 0), [TestString[last - i].ToString(), string.Empty]);
                tracker.AddEdit(edit, input);
                input = edit.Apply(input);
            }
            AssertLinesAdd(tracker);
        }

        [Test]
        public void ChangeTracker_RemoveLineLeftToRight_SingleChange()
        {
            var tracker = new ChangeTracker();
            var input = new string[] { TestString };

            for (int i = 0; i < TestString.Length; i++)
            {
                var edit = new TextEdit(new ParsePosition(0, 0), new ParsePosition(0, 1), Array.Empty<string>());
                tracker.AddEdit(edit, input);
                input = edit.Apply(input);
            }
            AssertLineRemove(tracker);
        }

        [Test]
        public void ChangeTracker_RemoveLineRightToLeft_SingleChange()
        {
            var tracker = new ChangeTracker();
            var input = new string[] { TestString };
            var last = TestString.Length - 1;

            for (int i = 0; i < TestString.Length; i++)
            {
                var edit = new TextEdit(new ParsePosition(0, last - i), new ParsePosition(0, last - i + 1), Array.Empty<string>());
                tracker.AddEdit(edit, input);
                input = edit.Apply(input);
            }
            AssertLineRemove(tracker);
        }

        [Test]
        public void ChangeTracker_AddAndRemove_CancelsOut()
        {
            var tracker = new ChangeTracker();
            var input = new string[] { string.Empty };

            var edit1 = new TextEdit(new ParsePosition(0, 0), new ParsePosition(0, 0), [TestString]);
            var edit2 = new TextEdit(new ParsePosition(0, 0), new ParsePosition(0, TestString.Length), [string.Empty]);

            tracker.AddEdit(edit1, input);
            input = edit1.Apply(input);
            tracker.AddEdit(edit2, input);
            input = edit2.Apply(input);

            Assert.That(tracker.CurrentEdits.Count, Is.EqualTo(0));
        }

        [Test]
        public void ChangeTracker_AddAndRemoveLineBreak_CancelsOut()
        {
            var tracker = new ChangeTracker();
            var input = new string[] { TestString };

            var spaces = "     ";

            var edit1 = new TextEdit(new ParsePosition(0, 9), new ParsePosition(0, 9), [string.Empty, spaces]);
            var edit2 = new TextEdit(new ParsePosition(0, 9), new ParsePosition(1, spaces.Length), [string.Empty]);

            tracker.AddEdit(edit1, input);
            input = edit1.Apply(input);
            tracker.AddEdit(edit2, input);
            input = edit2.Apply(input);

            Assert.That(tracker.CurrentEdits.Count, Is.EqualTo(0));
        }

        [Test]
        public void ChangeTracker_RemoveAndAdd_CancelsOut()
        {
            var tracker = new ChangeTracker();
            var input = new string[] { TestString };

            var edit1 = new TextEdit(new ParsePosition(0, 0), new ParsePosition(0, TestString.Length), [string.Empty]);
            var edit2 = new TextEdit(new ParsePosition(0, 0), new ParsePosition(0, 0), [TestString]);

            tracker.AddEdit(edit1, input);
            input = edit1.Apply(input);
            tracker.AddEdit(edit2, input);
            input = edit2.Apply(input);

            Assert.That(tracker.CurrentEdits.Count, Is.EqualTo(0));
        }

        [Test]
        public void ChangeTracker_OverlapsCorrectly()
        {
            var tracker = new ChangeTracker();
            var input = new string[] { "abcd" };

            var edit1 = new TextEdit(new ParsePosition(0, 2), new ParsePosition(0, 2), ["efg"]);
            var edit2 = new TextEdit(new ParsePosition(0, 3), new ParsePosition(0, 6), ["hij"]);


            tracker.AddEdit(edit1, input);
            input = edit1.Apply(input);
            tracker.AddEdit(edit2, input);
            input = edit2.Apply(input);

            Assert.That(tracker.CurrentEdits.Count, Is.EqualTo(1));
            var edit = tracker.CurrentEdits.Single();
            Assert.That(edit.Start.Line, Is.EqualTo(0));
            Assert.That(edit.Start.Col, Is.EqualTo(2));
            Assert.That(edit.End.Line, Is.EqualTo(0));
            Assert.That(edit.End.Col, Is.EqualTo(3));
            Assert.That(edit.NewText[0], Is.EqualTo("ehij"));

            Assert.That(tracker.CurrentOldTexts.Single().Single(), Is.EqualTo("c"));
        }

        private static void AssertLineRemove(ChangeTracker tracker)
        {
            Assert.That(tracker.CurrentEdits.Count, Is.EqualTo(1));
            var singleChange = tracker.CurrentEdits.Single();
            Assert.That(singleChange.Start.Line, Is.EqualTo(0));
            Assert.That(singleChange.Start.Col, Is.EqualTo(0));
            Assert.That(singleChange.End.Line, Is.EqualTo(0));
            Assert.That(singleChange.End.Col, Is.EqualTo(TestString.Length));
            Assert.That(singleChange.NewText.Length, Is.EqualTo(1));
            Assert.That(singleChange.NewText[0], Is.EqualTo(string.Empty));
            Assert.That(tracker.CurrentOldTexts.Single().Single(), Is.EqualTo(TestString));
        }

        private static void AssertLineAdd(ChangeTracker tracker)
        {
            Assert.That(tracker.CurrentEdits.Count, Is.EqualTo(1));
            var singleChange = tracker.CurrentEdits.Single();
            Assert.That(singleChange.Start.Line, Is.EqualTo(0));
            Assert.That(singleChange.Start.Col, Is.EqualTo(0));
            Assert.That(singleChange.End.Line, Is.EqualTo(0));
            Assert.That(singleChange.End.Col, Is.EqualTo(0));
            Assert.That(singleChange.NewText.Length, Is.EqualTo(1));
            Assert.That(singleChange.NewText[0], Is.EqualTo(TestString));
            Assert.That(tracker.CurrentOldTexts.Single().Single(), Is.EqualTo(string.Empty));
        }

        private static void AssertLinesAdd(ChangeTracker tracker)
        {
            Assert.That(tracker.CurrentEdits.Count, Is.EqualTo(1));
            var singleChange = tracker.CurrentEdits.Single();
            Assert.That(singleChange.Start.Line, Is.EqualTo(0));
            Assert.That(singleChange.Start.Col, Is.EqualTo(0));
            Assert.That(singleChange.End.Line, Is.EqualTo(0));
            Assert.That(singleChange.End.Col, Is.EqualTo(0));
            Assert.That(singleChange.NewText.Length, Is.EqualTo(TestString.Length + 1));
            Assert.That(string.Join(string.Empty, singleChange.NewText), Is.EqualTo(TestString));
            Assert.That(tracker.CurrentOldTexts.Single().Single(), Is.EqualTo(string.Empty));
        }
    }
}
