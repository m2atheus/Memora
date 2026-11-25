using UnityEngine;

namespace Memora.Core
{
    /// <summary>
    /// Frame rate of the build. On phones and tablets Unity runs at 30 fps unless asked otherwise, which makes the
    /// card flips, piece hops and menu transitions visibly less smooth; the game asks for 60 fps there (the device
    /// still caps it to what it can do). Desktop keeps its VSync settings untouched. Runs once, before the first scene.
    /// </summary>
    public static class FrameRateSettings
    {
        public const int MobileTargetFrameRate = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            if (Application.isMobilePlatform) Application.targetFrameRate = MobileTargetFrameRate;
        }
    }
}
