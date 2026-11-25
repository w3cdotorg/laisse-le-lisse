// LllHaptics: the trackpad's taps for Laisse-le lisse (plan 24).
// Pattern values are NSHapticFeedbackPattern: 0 generic, 1 alignment, 2 level change.
#import <AppKit/AppKit.h>

int lll_haptic_version(void) { return 1; }

void lll_haptic_tap(int pattern)
{
    if (pattern < 0 || pattern > 2) pattern = 0;
    NSHapticFeedbackPattern p = (NSHapticFeedbackPattern)pattern;
    void (^tap)(void) = ^{
        [[NSHapticFeedbackManager defaultPerformer] performFeedbackPattern:p performanceTime:NSHapticFeedbackPerformanceTimeNow];
    };
    if ([NSThread isMainThread]) tap(); else dispatch_async(dispatch_get_main_queue(), tap);
}
