#nullable enable
using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Scripts.Core;

namespace Runtime.Tests
{
    /// <summary>
    /// Unit tests verifying <see cref="CrosshairLayout"/> center-screen coordinate math,
    /// visibility truth-table logic, and <c>32x32</c> <c>IcnCrosshair.png</c> bottom/right pixel geometry.
    /// </summary>
    [TestClass]
    [TestCategory("Unit")]
    public class CrosshairLayoutTests
    {
        #region Construction

        #region CrosshairLayoutTests
        /// <summary>
        /// Initializes a new instance of the <see cref="CrosshairLayoutTests"/> class.
        /// </summary>
        public CrosshairLayoutTests()
        {
        }
        #endregion CrosshairLayoutTests

        #endregion Construction

        #region Methods

        #region ComputeCenteredBounds_Default1280x720_PlacesMidpointAt640x360
        /// <summary>
        /// Verifies that the default <c>1280x720</c> viewport places the <c>32x32</c> crosshair top-left
        /// at <c>(624, 344)</c> so its <c>(16, 16)</c> midpoint lands on <c>(640, 360)</c>.
        /// </summary>
        [TestMethod]
        public void ComputeCenteredBounds_Default1280x720_PlacesMidpointAt640x360()
        {
            // Act
            CrosshairBounds bounds = CrosshairLayout.ComputeCenteredBounds(1280.0f, 720.0f);

            // Assert
            Assert.AreEqual(640.0f, bounds.CenterX, 1e-4f);
            Assert.AreEqual(360.0f, bounds.CenterY, 1e-4f);
            Assert.AreEqual(624.0f, bounds.OffsetLeft, 1e-4f);
            Assert.AreEqual(344.0f, bounds.OffsetTop, 1e-4f);
            Assert.AreEqual(32.0f, bounds.Width, 1e-4f);
            Assert.AreEqual(32.0f, bounds.Height, 1e-4f);
        }
        #endregion ComputeCenteredBounds_Default1280x720_PlacesMidpointAt640x360

        #region ComputeCenteredBounds_MultipleResolutionsAndOddDimensions_MaintainsExactMidpoint
        /// <summary>
        /// Verifies centered crosshair placement across <c>1920x1080</c>, ultrawide <c>2560x1080</c>,
        /// and odd <c>1281x721</c> viewport dimensions.
        /// </summary>
        [TestMethod]
        public void ComputeCenteredBounds_MultipleResolutionsAndOddDimensions_MaintainsExactMidpoint()
        {
            // Act
            CrosshairBounds fullHd = CrosshairLayout.ComputeCenteredBounds(1920.0f, 1080.0f);
            CrosshairBounds ultraWide = CrosshairLayout.ComputeCenteredBounds(2560.0f, 1080.0f);
            CrosshairBounds oddViewport = CrosshairLayout.ComputeCenteredBounds(1281.0f, 721.0f);

            // Assert
            Assert.AreEqual(960.0f, fullHd.CenterX, 1e-4f);
            Assert.AreEqual(540.0f, fullHd.CenterY, 1e-4f);
            Assert.AreEqual(944.0f, fullHd.OffsetLeft, 1e-4f);
            Assert.AreEqual(524.0f, fullHd.OffsetTop, 1e-4f);

            Assert.AreEqual(1280.0f, ultraWide.CenterX, 1e-4f);
            Assert.AreEqual(540.0f, ultraWide.CenterY, 1e-4f);
            Assert.AreEqual(1264.0f, ultraWide.OffsetLeft, 1e-4f);
            Assert.AreEqual(524.0f, ultraWide.OffsetTop, 1e-4f);

            Assert.AreEqual(640.5f, oddViewport.CenterX, 1e-4f);
            Assert.AreEqual(360.5f, oddViewport.CenterY, 1e-4f);
            Assert.AreEqual(624.5f, oddViewport.OffsetLeft, 1e-4f);
            Assert.AreEqual(344.5f, oddViewport.OffsetTop, 1e-4f);
        }
        #endregion ComputeCenteredBounds_MultipleResolutionsAndOddDimensions_MaintainsExactMidpoint

        #region ComputeCenteredBounds_NonFiniteZeroAndNegativeInputs_FallsBackSafely
        /// <summary>
        /// Verifies that <c>NaN</c>, <c>Infinity</c>, zero, and negative viewport or icon dimensions
        /// never propagate non-finite values and fall back to <c>32x32</c> icon bounds.
        /// </summary>
        [TestMethod]
        public void ComputeCenteredBounds_NonFiniteZeroAndNegativeInputs_FallsBackSafely()
        {
            // Act
            CrosshairBounds nanBounds = CrosshairLayout.ComputeCenteredBounds(
                float.NaN,
                float.PositiveInfinity,
                float.NegativeInfinity,
                float.NaN);
            CrosshairBounds negativeBounds = CrosshairLayout.ComputeCenteredBounds(-640.0f, -360.0f, 0.0f, -16.0f);

            // Assert
            Assert.IsTrue(float.IsFinite(nanBounds.CenterX));
            Assert.IsTrue(float.IsFinite(nanBounds.CenterY));
            Assert.IsTrue(float.IsFinite(nanBounds.OffsetLeft));
            Assert.IsTrue(float.IsFinite(nanBounds.OffsetTop));
            Assert.AreEqual(0.0f, nanBounds.CenterX, 1e-4f);
            Assert.AreEqual(0.0f, nanBounds.CenterY, 1e-4f);
            Assert.AreEqual(-16.0f, nanBounds.OffsetLeft, 1e-4f);
            Assert.AreEqual(-16.0f, nanBounds.OffsetTop, 1e-4f);
            Assert.AreEqual(32.0f, nanBounds.Width, 1e-4f);
            Assert.AreEqual(32.0f, nanBounds.Height, 1e-4f);

            Assert.AreEqual(0.0f, negativeBounds.CenterX, 1e-4f);
            Assert.AreEqual(0.0f, negativeBounds.CenterY, 1e-4f);
            Assert.AreEqual(-16.0f, negativeBounds.OffsetLeft, 1e-4f);
            Assert.AreEqual(-16.0f, negativeBounds.OffsetTop, 1e-4f);
            Assert.AreEqual(32.0f, negativeBounds.Width, 1e-4f);
            Assert.AreEqual(32.0f, negativeBounds.Height, 1e-4f);
        }
        #endregion ComputeCenteredBounds_NonFiniteZeroAndNegativeInputs_FallsBackSafely

        #region ShouldBeVisible_AllBooleanCombinations_MatchesExpectedTruthTable
        /// <summary>
        /// Verifies all 8 boolean combinations of <see cref="CrosshairLayout.ShouldBeVisible"/>.
        /// </summary>
        [TestMethod]
        public void ShouldBeVisible_AllBooleanCombinations_MatchesExpectedTruthTable()
        {
            // Assert
            Assert.IsFalse(CrosshairLayout.ShouldBeVisible(false, false, false));
            Assert.IsFalse(CrosshairLayout.ShouldBeVisible(false, false, true));
            Assert.IsFalse(CrosshairLayout.ShouldBeVisible(false, true, false));
            Assert.IsFalse(CrosshairLayout.ShouldBeVisible(false, true, true));

            Assert.IsTrue(CrosshairLayout.ShouldBeVisible(true, false, false));
            Assert.IsFalse(CrosshairLayout.ShouldBeVisible(true, false, true));
            Assert.IsTrue(CrosshairLayout.ShouldBeVisible(true, true, false));
            Assert.IsTrue(CrosshairLayout.ShouldBeVisible(true, true, true));
        }
        #endregion ShouldBeVisible_AllBooleanCombinations_MatchesExpectedTruthTable

        #region ShouldBeVisibleDuringGameplay_WhenSystemPaused_AlwaysReturnsFalse
        /// <summary>
        /// Verifies that <see cref="CrosshairLayout.ShouldBeVisibleDuringGameplay"/>
        /// suppresses crosshair visibility whenever system pause is active.
        /// </summary>
        [TestMethod]
        public void ShouldBeVisibleDuringGameplay_WhenSystemPaused_AlwaysReturnsFalse()
        {
            // Assert
            Assert.IsFalse(CrosshairLayout.ShouldBeVisibleDuringGameplay(true, true, false, true));
            Assert.IsFalse(CrosshairLayout.ShouldBeVisibleDuringGameplay(true, true, true, true));
            Assert.IsFalse(CrosshairLayout.ShouldBeVisibleDuringGameplay(true, false, false, true));
            Assert.IsTrue(CrosshairLayout.ShouldBeVisibleDuringGameplay(true, true, true, false));
            Assert.IsTrue(CrosshairLayout.ShouldBeVisibleDuringGameplay(true, false, false, false));
            Assert.IsFalse(CrosshairLayout.ShouldBeVisibleDuringGameplay(true, false, true, false));
        }
        #endregion ShouldBeVisibleDuringGameplay_WhenSystemPaused_AlwaysReturnsFalse

        #region CrosshairPngAsset_HeaderAndQuadrantAlphaMask_HasOnlyBottomAndRightToCenterLines
        /// <summary>
        /// Verifies that both Tier-1 (<c>res/ui/IcnCrosshair.png</c>) and Tier-2
        /// (<c>src/Runtime/assets/ui/IcnCrosshair.png</c>) exist, are byte-identical <c>32x32</c> 8-bit RGBA PNGs,
        /// contain opaque pixels along the bottom-to-center and right-to-center arms, and keep all top and left pixels transparent.
        /// </summary>
        [TestMethod]
        public void CrosshairPngAsset_HeaderAndQuadrantAlphaMask_HasOnlyBottomAndRightToCenterLines()
        {
            // Arrange
            string repoRoot = this.FindRepositoryRoot();
            string tier1Path = Path.Combine(repoRoot, "res", "ui", "IcnCrosshair.png");
            string tier2Path = Path.Combine(repoRoot, "src", "Runtime", "assets", "ui", "IcnCrosshair.png");

            Assert.IsTrue(File.Exists(tier1Path), $"Missing Tier-1 PNG: {tier1Path}");
            Assert.IsTrue(File.Exists(tier2Path), $"Missing Tier-2 PNG: {tier2Path}");

            byte[] tier1Bytes = File.ReadAllBytes(tier1Path);
            byte[] tier2Bytes = File.ReadAllBytes(tier2Path);
            Assert.IsTrue(tier1Bytes.SequenceEqual(tier2Bytes), "Tier-1 and Tier-2 IcnCrosshair.png files must match.");

            // Act
            byte[] rgbaPixels = this.DecodeRgbaPng32x32(tier2Bytes, out int width, out int height, out byte bitDepth, out byte colorType);

            // Assert
            Assert.AreEqual(32, width);
            Assert.AreEqual(32, height);
            Assert.AreEqual((byte)8, bitDepth);
            Assert.AreEqual((byte)6, colorType);

            int y = 0;
            while (y < 32)
            {
                int x = 0;
                while (x < 32)
                {
                    byte alpha = rgbaPixels[((y * 32) + x) * 4 + 3];
                    bool isRightArmFill = (x >= 15 && x <= 29) && (y >= 15 && y <= 16);
                    bool isBottomArmFill = (x >= 15 && x <= 16) && (y >= 15 && y <= 29);

                    if (isRightArmFill || isBottomArmFill)
                    {
                        Assert.IsGreaterThanOrEqualTo((byte)200, alpha, $"Expected opaque crosshair line pixel at ({x}, {y}), got alpha={alpha}.");
                    }
                    else if (x < 14 || y < 14 || x == 0 || y == 0 || x == 31 || y == 31)
                    {
                        Assert.AreEqual((byte)0, alpha, $"Expected strictly transparent pixel at ({x}, {y}) so no top/left lines exist.");
                    }
                    else
                    {
                        //Do nothing
                    }

                    x++;
                }

                y++;
            }
        }
        #endregion CrosshairPngAsset_HeaderAndQuadrantAlphaMask_HasOnlyBottomAndRightToCenterLines

        #region FindRepositoryRoot
        /// <summary>
        /// Walks parent directories from <see cref="AppContext.BaseDirectory"/> to locate the repository root.
        /// </summary>
        /// <returns>The resolved repository root directory path.</returns>
        private string FindRepositoryRoot()
        {
            string result = string.Empty;
            DirectoryInfo? current = new DirectoryInfo(AppContext.BaseDirectory);

            while (current != null && string.IsNullOrEmpty(result))
            {
                string candidateSln = Path.Combine(current.FullName, "src", "Runtime.sln");
                if (File.Exists(candidateSln))
                {
                    result = current.FullName;
                }
                else
                {
                    current = current.Parent;
                }
            }

            Assert.IsFalse(string.IsNullOrEmpty(result), "Unable to resolve repository root containing src/Runtime.sln.");
            return result;
        }
        #endregion FindRepositoryRoot

        #region DecodeRgbaPng32x32
        /// <summary>
        /// Decodes an uncompressed-filter (<c>filter = 0</c>) 8-bit RGBA PNG byte buffer for pixel-level verification.
        /// </summary>
        /// <param name="pngBytes">Raw PNG file bytes.</param>
        /// <param name="width">Parsed <c>IHDR</c> width in pixels.</param>
        /// <param name="height">Parsed <c>IHDR</c> height in pixels.</param>
        /// <param name="bitDepth">Parsed <c>IHDR</c> bit depth.</param>
        /// <param name="colorType">Parsed <c>IHDR</c> color type.</param>
        /// <returns>Contiguous <c>width * height * 4</c> RGBA pixel buffer.</returns>
        private byte[] DecodeRgbaPng32x32(
            byte[] pngBytes,
            out int width,
            out int height,
            out byte bitDepth,
            out byte colorType)
        {
            byte[] result = Array.Empty<byte>();
            width = 0;
            height = 0;
            bitDepth = 0;
            colorType = 0;

            byte[] expectedSignature = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            Assert.IsGreaterThan(33, pngBytes.Length, "PNG buffer is too short.");
            Assert.IsTrue(pngBytes.AsSpan(0, 8).SequenceEqual(expectedSignature), "Invalid PNG file signature.");

            using MemoryStream compressedIdat = new MemoryStream();
            int offset = 8;
            bool reachedIend = false;

            while (offset + 12 <= pngBytes.Length && !reachedIend)
            {
                int chunkLength = (int)BinaryPrimitives.ReadUInt32BigEndian(pngBytes.AsSpan(offset, 4));
                string chunkType = System.Text.Encoding.ASCII.GetString(pngBytes, offset + 4, 4);
                int dataStart = offset + 8;

                if (chunkType == "IHDR")
                {
                    width = (int)BinaryPrimitives.ReadUInt32BigEndian(pngBytes.AsSpan(dataStart, 4));
                    height = (int)BinaryPrimitives.ReadUInt32BigEndian(pngBytes.AsSpan(dataStart + 4, 4));
                    bitDepth = pngBytes[dataStart + 8];
                    colorType = pngBytes[dataStart + 9];
                }
                else if (chunkType == "IDAT")
                {
                    compressedIdat.Write(pngBytes, dataStart, chunkLength);
                }
                else if (chunkType == "IEND")
                {
                    reachedIend = true;
                }
                else
                {
                    //Do nothing
                }

                offset = dataStart + chunkLength + 4;
            }

            compressedIdat.Position = 0;
            using ZLibStream zlib = new ZLibStream(compressedIdat, CompressionMode.Decompress);
            using MemoryStream decompressed = new MemoryStream();
            zlib.CopyTo(decompressed);
            byte[] scanlines = decompressed.ToArray();

            int stride = width * 4;
            Assert.HasCount(height * (stride + 1), scanlines, "Unexpected decompressed PNG scanline buffer size.");

            result = new byte[width * height * 4];
            int row = 0;
            while (row < height)
            {
                int srcRowOffset = row * (stride + 1);
                byte filterType = scanlines[srcRowOffset];
                Assert.AreEqual((byte)0, filterType, $"Expected filter type 0 on row {row}.");
                Buffer.BlockCopy(scanlines, srcRowOffset + 1, result, row * stride, stride);
                row++;
            }

            return result;
        }
        #endregion DecodeRgbaPng32x32

        #endregion Methods
    }
}
