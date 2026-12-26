using SproutlingTrek.Core.Graphics;

namespace SproutlingTrek.Core.Tests;

[TestClass]
public class PngEncoderTests
{
    [TestMethod]
    public void Canvas_Encoded_StartsWithPngSignatureAndHasScaledSize()
    {
        var c = new Canvas(10, 6);
        var png = PngEncoder.Encode(c, 3);

        CollectionAssert.AreEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png.Take(8).ToArray());
        int width = (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19];
        int height = (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23];
        Assert.AreEqual(30, width);
        Assert.AreEqual(18, height);
    }

    [TestMethod]
    public void SeveralIconSizes_PackedAsIco_HeaderListsEachImage()
    {
        var images = new[] { 16, 32, 256 }.Select(s => (s, PngEncoder.Encode(PngEncoder.IconCanvas(s)))).ToList();

        var ico = PngEncoder.EncodeIco(images);

        Assert.AreEqual(0, BitConverter.ToUInt16(ico, 0));
        Assert.AreEqual(1, BitConverter.ToUInt16(ico, 2));
        Assert.AreEqual(3, BitConverter.ToUInt16(ico, 4));
        Assert.AreEqual(16, ico[6]);
        Assert.AreEqual(0, ico[6 + 32], "256-pixel entries are written as 0");
        Assert.AreEqual(ico.Length, BitConverter.ToInt32(ico, 6 + 32 + 12) + images[2].Item2.Length);
    }

    [TestMethod]
    public void IconCanvas_Drawn_HasOpaquePixelsInTheMiddleAndClearCorners()
    {
        var c = PngEncoder.IconCanvas(48);

        Assert.AreEqual(0, c.Get(0, 0) >>> 24);
        Assert.IsTrue(c.Pixels.Count(p => (p >>> 24) == 0xFF) > 100);
    }
}
