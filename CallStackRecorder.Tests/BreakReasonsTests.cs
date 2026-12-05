using CallStackRecorder.Capture;
using CallStackRecorder.Models;
using NUnit.Framework;

namespace CallStackRecorder.Tests
{
    [TestFixture]
    public class BreakReasonsTests
    {
        // Values of EnvDTE.dbgEventReason, checked against envdte.dll from Visual Studio 17.14.
        [TestCase(9, BreakReason.Breakpoint)]
        [TestCase(8, BreakReason.Step)]
        [TestCase(10, BreakReason.ExceptionThrown)]
        [TestCase(11, BreakReason.ExceptionNotHandled)]
        [TestCase(12, BreakReason.UserBreak)]
        [TestCase(1, BreakReason.Other)]
        [TestCase(2, BreakReason.Other)]
        [TestCase(5, BreakReason.Other)]
        [TestCase(13, BreakReason.Other)]
        [TestCase(999, BreakReason.Other)]
        public void FromDteEventReason_MapsEveryValue(int dbgEventReason, BreakReason expected)
        {
            Assert.That(BreakReasons.FromDteEventReason(dbgEventReason), Is.EqualTo(expected));
        }

        [Test]
        public void ShouldCapture_ByDefault_OnlyBreakpoints()
        {
            Assert.That(BreakReasons.ShouldCapture(BreakReason.Breakpoint, includeNonBreakpointBreaks: false), Is.True);
            Assert.That(BreakReasons.ShouldCapture(BreakReason.Step, includeNonBreakpointBreaks: false), Is.False);
            Assert.That(BreakReasons.ShouldCapture(BreakReason.ExceptionThrown, includeNonBreakpointBreaks: false), Is.False);
            Assert.That(BreakReasons.ShouldCapture(BreakReason.ExceptionNotHandled, includeNonBreakpointBreaks: false), Is.False);
            Assert.That(BreakReasons.ShouldCapture(BreakReason.UserBreak, includeNonBreakpointBreaks: false), Is.False);
            Assert.That(BreakReasons.ShouldCapture(BreakReason.Other, includeNonBreakpointBreaks: false), Is.False);
        }

        [TestCase(BreakReason.Breakpoint)]
        [TestCase(BreakReason.Step)]
        [TestCase(BreakReason.ExceptionThrown)]
        [TestCase(BreakReason.UserBreak)]
        [TestCase(BreakReason.Other)]
        public void ShouldCapture_WhenEnabled_EveryBreak(BreakReason reason)
        {
            Assert.That(BreakReasons.ShouldCapture(reason, includeNonBreakpointBreaks: true), Is.True);
        }
    }
}
