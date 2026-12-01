// Taptic Engine taps for Haptics.cs. Styles: 0 light, 1 medium, 2 heavy, 3 soft, 4 rigid.
// Soft and rigid need iOS 13; older systems fall back to light and heavy. No-op where there is no Taptic Engine.
#import <UIKit/UIKit.h>

extern "C" void GameHaptics_Impact(int style)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        UIImpactFeedbackStyle feedback = UIImpactFeedbackStyleLight;
        switch (style)
        {
            case 1: feedback = UIImpactFeedbackStyleMedium; break;
            case 2: feedback = UIImpactFeedbackStyleHeavy; break;
            case 3:
                if (@available(iOS 13.0, *)) feedback = UIImpactFeedbackStyleSoft;
                break;
            case 4:
                if (@available(iOS 13.0, *)) feedback = UIImpactFeedbackStyleRigid;
                else feedback = UIImpactFeedbackStyleHeavy;
                break;
            default: break;
        }
        UIImpactFeedbackGenerator *generator = [[UIImpactFeedbackGenerator alloc] initWithStyle:feedback];
        [generator prepare];
        [generator impactOccurred];
    });
}
