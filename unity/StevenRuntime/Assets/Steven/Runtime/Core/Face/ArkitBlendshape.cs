namespace Steven.Core.Face
{
    /// <summary>
    /// Canonical facial channel set: the 52 ARKit blendshapes. The character mesh MUST name its
    /// blendshapes exactly as the enum member names (camelCase, e.g. "jawOpen"). Order here is the
    /// canonical index order used by <see cref="FaceFrame"/>; do not reorder.
    /// </summary>
    public enum ArkitBlendshape
    {
        eyeBlinkLeft, eyeLookDownLeft, eyeLookInLeft, eyeLookOutLeft, eyeLookUpLeft, eyeSquintLeft, eyeWideLeft,
        eyeBlinkRight, eyeLookDownRight, eyeLookInRight, eyeLookOutRight, eyeLookUpRight, eyeSquintRight, eyeWideRight,
        jawForward, jawLeft, jawRight, jawOpen,
        mouthClose, mouthFunnel, mouthPucker, mouthLeft, mouthRight,
        mouthSmileLeft, mouthSmileRight, mouthFrownLeft, mouthFrownRight,
        mouthDimpleLeft, mouthDimpleRight, mouthStretchLeft, mouthStretchRight,
        mouthRollLower, mouthRollUpper, mouthShrugLower, mouthShrugUpper,
        mouthPressLeft, mouthPressRight, mouthLowerDownLeft, mouthLowerDownRight,
        mouthUpperUpLeft, mouthUpperUpRight,
        browDownLeft, browDownRight, browInnerUp, browOuterUpLeft, browOuterUpRight,
        cheekPuff, cheekSquintLeft, cheekSquintRight,
        noseSneerLeft, noseSneerRight,
        tongueOut,
    }

    public static class ArkitBlendshapes
    {
        public const int Count = 52;

        /// <summary>Channels owned by speech while a viseme is active (jaw, mouth, cheekPuff, tongue).</summary>
        public static bool IsMouthRegion(ArkitBlendshape c) =>
            (c >= ArkitBlendshape.jawForward && c <= ArkitBlendshape.mouthUpperUpRight)
            || c == ArkitBlendshape.cheekPuff
            || c == ArkitBlendshape.tongueOut;
    }
}
