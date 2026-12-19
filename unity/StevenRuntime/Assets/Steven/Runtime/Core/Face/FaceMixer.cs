namespace Steven.Core.Face
{
    /// <summary>
    /// Combines facial layers into one frame. Precedence (docs/03-character-asset-requirements.md, "Face layering"):
    ///  1. Expression  — base for every channel.
    ///  2. Speech      — mouth-region channels crossfade from expression toward the viseme pose by speechMix.
    ///  3. Blink       — eyeBlinkLeft/Right take max(current, blink) so blinks always read.
    /// Output is clamped to [0,1]. Allocation-free; safe to call every frame.
    /// </summary>
    public static class FaceMixer
    {
        public static void Mix(FaceFrame expression, FaceFrame viseme, float speechMix,
                               float blinkLeft, float blinkRight, FaceFrame output)
        {
            float s = Clamp01(speechMix);
            for (int i = 0; i < ArkitBlendshapes.Count; i++)
            {
                float e = expression.Weights[i];
                float v = ArkitBlendshapes.IsMouthRegion((ArkitBlendshape)i) ? e + (viseme.Weights[i] - e) * s : e;
                output.Weights[i] = Clamp01(v);
            }

            int bl = (int)ArkitBlendshape.eyeBlinkLeft, br = (int)ArkitBlendshape.eyeBlinkRight;
            output.Weights[bl] = Max(output.Weights[bl], Clamp01(blinkLeft));
            output.Weights[br] = Max(output.Weights[br], Clamp01(blinkRight));
        }

        private static float Clamp01(float x) => x < 0f ? 0f : (x > 1f ? 1f : x);
        private static float Max(float a, float b) => a > b ? a : b;
    }
}
