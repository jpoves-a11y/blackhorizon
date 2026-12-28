// What Unity does not tell about an iPhone: how hot it is, whether it saves power, its pixels per point, and its haptic engine.
// The C# side is Performance/Device.cs.

#import <UIKit/UIKit.h>

extern "C" UIView* UnityGetGLView();

extern "C"
{
    // 0 nominal, 1 fair, 2 serious, 3 critical; the same order as ThermalState in C#.
    int BHThermalState()
    {
        return (int)NSProcessInfo.processInfo.thermalState;
    }

    int BHSavingPower()
    {
        return NSProcessInfo.processInfo.lowPowerModeEnabled ? 1 : 0;
    }

    // Asks the view instead of the screen, because Unity can be set to draw with fewer pixels than the screen has.
    float BHPixelsPerPoint()
    {
        return (float)UnityGetGLView().contentScaleFactor;
    }

    // weight: 0 light, 1 medium, 2 heavy. strength: 0..1.
    void BHTap(int weight, float strength)
    {
        static UIImpactFeedbackGenerator* generators[3];
        if (weight < 0 || weight > 2)
        {
            return;
        }

        if (generators[weight] == nil)
        {
            const UIImpactFeedbackStyle styles[3] = { UIImpactFeedbackStyleLight, UIImpactFeedbackStyleMedium, UIImpactFeedbackStyleHeavy };
            generators[weight] = [[UIImpactFeedbackGenerator alloc] initWithStyle: styles[weight]];
        }

        [generators[weight] impactOccurredWithIntensity: strength];
        // The haptic engine falls asleep after a moment. Waking it now makes the next tap immediate.
        [generators[weight] prepare];
    }
}
