using System;

namespace Steven.Core.Face
{
    /// <summary>Semantic expressions the host may request. Each maps to a FaceFrame in the character's expression profile.</summary>
    public enum ExpressionId
    {
        Neutral, Happy, Amused, Concerned, Curious, Focused, Surprised, Apologetic,
    }

    /// <summary>The 15 Oculus/OVR-style visemes (wire ids are lowercase: sil, pp, ff, ...).</summary>
    public enum Viseme
    {
        Sil, PP, FF, TH, DD, KK, CH, SS, NN, RR, AA, E, IH, OH, OU,
    }

    /// <summary>One pose: a weight in [0,1] for each of the 52 canonical channels.</summary>
    public sealed class FaceFrame
    {
        public readonly float[] Weights = new float[ArkitBlendshapes.Count];

        public float this[ArkitBlendshape c]
        {
            get => Weights[(int)c];
            set => Weights[(int)c] = value;
        }

        public void Clear() => Array.Clear(Weights, 0, Weights.Length);

        public void CopyFrom(FaceFrame other) => Array.Copy(other.Weights, Weights, Weights.Length);
    }

    /// <summary>
    /// Implemented by the engine layer (e.g. a SkinnedMeshRenderer adapter). Receives final channel
    /// weights in [0,1]; the implementation owns the mapping to mesh blendshape indices and the x100 scale Unity uses.
    /// </summary>
    public interface IBlendshapeSink
    {
        /// <summary>True if the bound mesh has this channel. Missing channels are ignored, not errors.</summary>
        bool Supports(ArkitBlendshape channel);

        void Apply(FaceFrame frame);
    }
}
