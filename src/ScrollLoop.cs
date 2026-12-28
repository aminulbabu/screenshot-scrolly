using System;
using System.Threading.Tasks;

namespace ScreenshotScrolly
{
    /// <summary>Scrolls and captures step by step until the end of the page. The mouse and the screen are given from outside.</summary>
    sealed class ScrollLoop
    {
        const int MaxAwaySteps = 10; // in a row, so a mouse that never comes back cannot keep it running forever

        public int MaxHeight = 40000;
        public int RetryPause = 600; // slow page or content still loading

        readonly Func<int, Task> wheel;
        readonly Func<Task<Frame>> capture;
        readonly Func<bool> mouseOutside, stopped;

        public ScrollLoop(Func<int, Task> wheel, Func<Task<Frame>> capture, Func<bool> mouseOutside, Func<bool> stopped)
        {
            this.wheel = wheel;
            this.capture = capture;
            this.mouseOutside = mouseOutside;
            this.stopped = stopped;
        }

        /// <summary>Needs a stitcher that already has the first frame. Returns a warning for the user, or null.</summary>
        public async Task<string> Run(Stitcher stitcher, int areaHeight)
        {
            int notches = 1, perNotch = 0, measured = 0, failures = 0, awaySteps = 0;
            string warning = null;
            while (!stopped())
            {
                if (stitcher.TotalHeight >= MaxHeight)
                    return "The page is very long, so the picture stops at " + stitcher.TotalHeight + " pixels.";
                await wheel(notches);
                StitchResult result = stitcher.Add(await capture(), notches * perNotch);
                bool away = mouseOutside(); // then another window may have got the wheel
                if (result != StitchResult.Moved)
                {
                    await Task.Delay(RetryPause);
                    result = stitcher.Add(await capture(), notches * perNotch);
                }
                if (result == StitchResult.Lost) return "The page changed too much while scrolling, so the picture may be incomplete.";
                if (result == StitchResult.Still)
                {
                    if (away)
                    {
                        warning = "The mouse moved away while scrolling, so the picture may be incomplete.";
                        if (++awaySteps == MaxAwaySteps) break;
                    }
                    else if (++failures == 2) break; // end of the page
                    continue;
                }
                failures = 0;
                awaySteps = 0;
                // The larger of the last two values: one odd notch is forgotten, one small step does not cause a jump.
                int before = measured;
                measured = stitcher.LastShift / notches;
                perNotch = Math.Max(before, measured);
                notches = Math.Max(1, Math.Min(Math.Min(6, notches * 2), areaHeight * 45 / 100 / Math.Max(1, perNotch)));
            }
            return warning;
        }
    }
}
