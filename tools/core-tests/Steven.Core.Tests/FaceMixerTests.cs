using Steven.Core.Face;
using Xunit;

public class FaceMixerTests
{
    [Fact]
    public void ChannelCountIs52() => Assert.Equal(ArkitBlendshapes.Count, System.Enum.GetValues(typeof(ArkitBlendshape)).Length);

    [Fact]
    public void SpeechOnlyAffectsMouthRegion()
    {
        var expr = new FaceFrame();
        expr[ArkitBlendshape.mouthSmileLeft] = 0.8f;
        expr[ArkitBlendshape.browInnerUp] = 0.5f;
        var vis = new FaceFrame();
        vis[ArkitBlendshape.jawOpen] = 0.6f;
        vis[ArkitBlendshape.browInnerUp] = 1f; // must be ignored: not mouth region
        var o = new FaceFrame();

        FaceMixer.Mix(expr, vis, 1f, 0f, 0f, o);

        Assert.Equal(0.6f, o[ArkitBlendshape.jawOpen], 4);
        Assert.Equal(0f, o[ArkitBlendshape.mouthSmileLeft], 4);   // fully replaced by viseme pose at speechMix 1
        Assert.Equal(0.5f, o[ArkitBlendshape.browInnerUp], 4);
    }

    [Fact]
    public void PartialSpeechMixCrossfades()
    {
        var expr = new FaceFrame(); expr[ArkitBlendshape.mouthSmileLeft] = 0.8f;
        var vis = new FaceFrame(); vis[ArkitBlendshape.jawOpen] = 0.6f;
        var o = new FaceFrame();
        FaceMixer.Mix(expr, vis, 0.5f, 0f, 0f, o);
        Assert.Equal(0.4f, o[ArkitBlendshape.mouthSmileLeft], 4);
        Assert.Equal(0.3f, o[ArkitBlendshape.jawOpen], 4);
    }

    [Fact]
    public void BlinkTakesMaxAndOutputIsClamped()
    {
        var expr = new FaceFrame();
        expr[ArkitBlendshape.eyeBlinkLeft] = 0.3f;
        expr[ArkitBlendshape.cheekSquintLeft] = 1.7f;
        var o = new FaceFrame();
        FaceMixer.Mix(expr, new FaceFrame(), 0f, 1f, 0.1f, o);
        Assert.Equal(1f, o[ArkitBlendshape.eyeBlinkLeft], 4);
        Assert.Equal(0.1f, o[ArkitBlendshape.eyeBlinkRight], 4);
        Assert.Equal(1f, o[ArkitBlendshape.cheekSquintLeft], 4);
    }

    [Fact]
    public void MouthRegionClassification()
    {
        Assert.True(ArkitBlendshapes.IsMouthRegion(ArkitBlendshape.jawOpen));
        Assert.True(ArkitBlendshapes.IsMouthRegion(ArkitBlendshape.mouthUpperUpRight));
        Assert.True(ArkitBlendshapes.IsMouthRegion(ArkitBlendshape.tongueOut));
        Assert.True(ArkitBlendshapes.IsMouthRegion(ArkitBlendshape.cheekPuff));
        Assert.False(ArkitBlendshapes.IsMouthRegion(ArkitBlendshape.eyeWideRight));
        Assert.False(ArkitBlendshapes.IsMouthRegion(ArkitBlendshape.browDownLeft));
        Assert.False(ArkitBlendshapes.IsMouthRegion(ArkitBlendshape.cheekSquintLeft));
    }
}
