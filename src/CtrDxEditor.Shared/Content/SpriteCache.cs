using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

using CtrDxEditor.Core.Atlas;
using CtrDxEditor.Core.Editing;
using CtrDxEditor.Core.Geometry;

namespace CtrDxEditor.Content
{
    /// <summary>
    /// One resolved layer ready to draw: its atlas bitmap, the frame within it, and whether the trimmed
    /// frame is centered on the anchor (see <see cref="SpriteLayer.CenterOnFrame"/>).
    /// </summary>
    public readonly record struct SpriteLayerDraw(Bitmap Bitmap, AtlasFrame Frame, bool CenterOnFrame = false);

    /// <summary>
    /// A fully resolved, composited object sprite: ordered layers plus per-object scale.
    /// <paramref name="Variants"/> are the resolved decorative back-layer choices (one is drawn per
    /// placed instance, behind <paramref name="Layers"/>); empty for objects without variants.
    /// </summary>
    public sealed record ObjectSprite(
        IReadOnlyList<SpriteLayerDraw> Layers,
        double Scale,
        IReadOnlyList<SpriteLayerDraw>? Variants = null)
    {
        /// <summary>Resolved decorative back-layer variants; empty when the object has none.</summary>
        public IReadOnlyList<SpriteLayerDraw> Variants { get; init; } = Variants ?? [];
    }

    /// <summary>The rope Christmas lights atlas: its bitmap and the light bulb frames.</summary>
    public sealed record ChristmasLightsArt(Bitmap Bitmap, IReadOnlyList<AtlasFrame> Frames);

    /// <summary>The water tile atlas: quads 0-3 are shadow-down, shadow-up, back, and top.</summary>
    public sealed record WaterArt(Bitmap Bitmap, IReadOnlyList<AtlasFrame> Frames);

    /// <summary>Reads sprite atlases from a preloaded platform content store.</summary>
    public sealed class SpriteCache(IContentStore store, string imageExtension = ".png")
    {
        private const string XmasLightsJson = "images/christmas_lights.json";
        private const string XmasLightsImageBase = "images/christmas_lights";
        private const string WaterTileJson = "images/water_tile.json";
        private const string WaterTileImageBase = "images/water_tile";
        private const int EarthArtQuad = 23;

        private readonly Dictionary<string, Bitmap> _bitmaps = [];
        private readonly Dictionary<string, Atlas> _atlases = [];
        private readonly Dictionary<string, Bitmap?> _thumbnails = [];
        private readonly HashSet<string> _unavailableElements = [];
        // Non-default candy skins (index 1..) are loaded on demand, not during preload. Concurrent so an
        // off-thread picker preload and the UI-thread canvas render can both resolve skins without racing.
        private readonly ConcurrentDictionary<int, Bitmap?> _candyBitmaps = new();
        private readonly ConcurrentDictionary<int, Atlas?> _candyAtlases = new();
        // Concurrent so the UI-thread canvas render and an off-thread thumbnail preload can both
        // resolve backgrounds without racing the cache.
        private readonly ConcurrentDictionary<int, Bitmap?> _backgrounds = new();
        private readonly ConcurrentDictionary<int, Bitmap?> _backgroundsP2 = new();
        private readonly ConcurrentDictionary<int, Bitmap?> _backgroundThumbnails = new();

        /// <summary>
        /// Elements whose sprite art is absent from the installed content bundle, as discovered by
        /// <see cref="PreloadAsync"/>. Empty for a bundle that matches this editor build.
        /// </summary>
        /// <remarks>
        /// Populated only for elements that <em>have</em> a <see cref="VisualDescriptor"/> whose atlas
        /// would not load. An element with no descriptor at all is not listed here, because it is
        /// deliberately sprite-less rather than missing, and must keep its place in the palette.
        /// </remarks>
        public IReadOnlyCollection<string> UnavailableElements => _unavailableElements;

        /// <summary>Whether an element's sprite art is missing from the installed content bundle.</summary>
        /// <param name="element">The object's XML element name.</param>
        /// <returns><see langword="true"/> when the element has a descriptor but its atlas could not be loaded.</returns>
        public bool IsUnavailable(string element)
        {
            return _unavailableElements.Contains(element);
        }

        /// <summary>Reads a non-sprite content asset from the active platform store.</summary>
        /// <param name="relativePath">Manifest-relative content path.</param>
        /// <returns>The asset bytes.</returns>
        internal byte[] ReadContentBytes(string relativePath)
        {
            return store.ReadBytes(relativePath);
        }

        /// <summary>
        /// Per-background secondary (p2) layer Y offset in p1 <em>texture</em> pixels, from the game's pack
        /// config (<c>boxBackgroundP2Y</c> in ctroriginal_packs.json). Index is the background id (1..17);
        /// only bgr_01..bgr_11 ship a p2 layer, so ids 12..17 are 0 (no p2).
        /// </summary>
        /// <remarks>
        /// The game draws p2 inside the background's own scaled matrix (<c>GameScene.Draw</c>), so this
        /// offset is multiplied by the background's cover scale before it reaches the screen - see
        /// <see cref="GetBackgroundTextureWidth"/>. On art authored below the design width (bgr_11) the two
        /// differ by a quarter, which is the difference between p2 sitting on the seam and well above it.
        /// </remarks>
        private static readonly int[] BackgroundP2Y =
        [
            0,     // (id 0 unused)
            1120,  // bgr_01
            1044,  // bgr_02
            945,   // bgr_03
            960,   // bgr_04
            780,   // bgr_05
            951,   // bgr_06
            1102,  // bgr_07
            1118,  // bgr_08
            975,   // bgr_09
            991,   // bgr_10
            802,   // bgr_11
        ];

        /// <summary>
        /// The secondary background's Y offset in internal pixels for the given id, or 0 when the
        /// background has no p2 layer (ids &lt;= 0 or 12..17).
        /// </summary>
        public static int GetBackgroundP2Y(int id)
        {
            return id >= 1 && id < BackgroundP2Y.Length ? BackgroundP2Y[id] : 0;
        }

        /// <summary>
        /// The p1 art's authored pixel width per background id (1..17), which the game's
        /// <c>GetBackgroundCoverScale</c> measures the internal screen against. Ids outside the table fall
        /// back to the design width, the scale's own no-op.
        /// </summary>
        /// <remarks>
        /// Held here rather than read off the decoded bitmap because the canvas decodes every background to
        /// a fixed <see cref="BackgroundDecodeWidth"/>, which is what makes the art cheap to hold but also
        /// throws its authored size away. Aspect survives that decode; absolute size does not, and the cover
        /// scale needs the absolute size.
        /// </remarks>
        private static readonly int[] BackgroundTextureWidth =
        [
            0,     // (id 0 unused)
            2559,  // bgr_01
            2560,  // bgr_02
            2560,  // bgr_03
            2560,  // bgr_04
            2560,  // bgr_05
            2560,  // bgr_06
            2560,  // bgr_07
            2560,  // bgr_08
            2560,  // bgr_09
            2560,  // bgr_10
            2048,  // bgr_11
            2560,  // bgr_12
            2560,  // bgr_13
            2560,  // bgr_14
            2560,  // bgr_15
            2048,  // bgr_16
            2048,  // bgr_17
        ];

        /// <summary>
        /// The p1 art's authored pixel width for the given background id, or the game's design width for an
        /// id the table does not cover.
        /// </summary>
        public static double GetBackgroundTextureWidth(int id)
        {
            return id >= 1 && id < BackgroundTextureWidth.Length
                ? BackgroundTextureWidth[id]
                : BackgroundPlacement.ScreenWidth;
        }

        /// <summary>
        /// The earth decoration's center in p1 texture pixels (the game's <c>earthBgPosition</c>) for the
        /// given background id, or null when it has no earth layer. Only the cosmic box (bgr_08) does.
        /// </summary>
        public static Vec2? GetEarthBgPosition(int id)
        {
            return id == 8 ? new Vec2(1284, 724) : null;
        }

        /// <summary>
        /// The earth decoration art (obj_star_idle quad 23) drawn on top of the cosmic-box background,
        /// or null when the atlas isn't loaded. Center-anchored via <see cref="SpritePlacement"/>.
        /// </summary>
        public SpriteLayerDraw? GetEarthArt()
        {
            Bitmap? bitmap = LoadBitmap("images/obj_star_idle" + imageExtension);
            AtlasFrame? frame = LoadAtlas("images/obj_star_idle.json")?.At(EarthArtQuad);
            return bitmap is null || frame is null ? null : new SpriteLayerDraw(bitmap, frame);
        }

        /// <summary>
        /// The skinned inner-candy layer shown inside an active lantern, or null when its atlas isn't
        /// loaded. Skins 0–2 come from the preloaded obj_lantern atlas; skins 3+ load their candy atlas on
        /// demand (shared with the candy skin cache). Follows the active <paramref name="skin"/>.
        /// </summary>
        /// <param name="skin">Active candy skin index.</param>
        /// <returns>The resolved inner-candy layer, or <see langword="null"/> when its content is unavailable.</returns>
        public SpriteLayerDraw? GetLanternInnerCandy(int skin)
        {
            LanternInnerCandyFrame f = LanternInnerCandy.Resolve(skin);
            Bitmap? bitmap;
            Atlas? atlas;
            if (f.AtlasImageBase == "images/obj_lantern")
            {
                bitmap = LoadBitmap(f.AtlasImageBase + imageExtension);
                atlas = LoadAtlas(f.AtlasJsonPath);
            }
            else
            {
                bitmap = _candyBitmaps.GetOrAdd(skin, LoadCandyBitmap);
                atlas = _candyAtlases.GetOrAdd(skin, LoadCandyAtlas);
            }

            AtlasFrame? frame = atlas?.At(f.Quad);
            return bitmap is not null && frame is not null ? new SpriteLayerDraw(bitmap, frame) : null;
        }

        /// <summary>Creates a sprite cache for a desktop content folder.</summary>
        public SpriteCache(string contentRoot)
            : this(new FolderContentStore(contentRoot))
        {
            PreloadAsync().GetAwaiter().GetResult();
        }

        /// <summary>Loads every statically-known atlas image and frame table into memory once.</summary>
        /// <remarks>
        /// Each descriptor is loaded independently, so an installed bundle predating an object the editor
        /// has since gained costs only that object: its element joins
        /// <see cref="UnavailableElements"/> and the palette drops it, rather than the whole preload
        /// throwing and sending the user back through content setup. Levels that already place such an
        /// object still open - <see cref="GetSprite"/> returns null for it and the renderers skip it.
        /// </remarks>
        public async Task PreloadAsync()
        {
            // A shared atlas that is missing would otherwise be re-read once per descriptor using it,
            // turning one absent file into dozens of failed reads.
            HashSet<string> failedPaths = [];
            foreach (VisualDescriptor v in VisualDescriptorMap.ByElement.Values)
            {
                if (!await TryPreloadDescriptorAsync(v, failedPaths))
                {
                    _ = _unavailableElements.Add(v.Element);
                }
            }

            // Seasonal rope lights. Optional: a bundle without the atlas just renders
            // ropes bare, so a load failure must not break the whole preload.
            try
            {
                string imagePath = XmasLightsImageBase + imageExtension;
                if (!_bitmaps.ContainsKey(imagePath))
                {
                    byte[] bytes = await store.ReadBytesAsync(imagePath);
                    using MemoryStream ms = new(bytes);
                    _bitmaps[imagePath] = new Bitmap(ms);
                }
                if (!_atlases.ContainsKey(XmasLightsJson))
                {
                    string json = await store.ReadTextAsync(XmasLightsJson);
                    _atlases[XmasLightsJson] = new Atlas(AtlasJsonLoader.ParseFrames(json));
                }
            }
            catch (Exception)
            {
            }

            // Water tile art. Optional, mirroring the game: WaterElement.IsWaterTextureAvailable
            // disables water outright when the texture is missing, so a bundle without it must
            // render the level water-free rather than fail the whole preload.
            try
            {
                string imagePath = WaterTileImageBase + imageExtension;
                if (!_bitmaps.ContainsKey(imagePath))
                {
                    byte[] bytes = await store.ReadBytesAsync(imagePath);
                    using MemoryStream ms = new(bytes);
                    _bitmaps[imagePath] = new Bitmap(ms);
                }
                if (!_atlases.ContainsKey(WaterTileJson))
                {
                    string json = await store.ReadTextAsync(WaterTileJson);
                    _atlases[WaterTileJson] = new Atlas(AtlasJsonLoader.ParseFrames(json));
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>The rope Christmas lights art, or null when the bundle doesn't include it.</summary>
        public ChristmasLightsArt? GetChristmasLights()
        {
            Bitmap? bitmap = LoadBitmap(XmasLightsImageBase + imageExtension);
            Atlas? atlas = LoadAtlas(XmasLightsJson);
            return bitmap is null || atlas is null || atlas.Frames.Count == 0
                ? null
                : new ChristmasLightsArt(bitmap, atlas.Frames);
        }

        /// <summary>
        /// The water tile art, or null when the bundle doesn't include it. Needs at least the four
        /// band quads (0-3); the remaining frames are bubbles and lights the editor does not draw.
        /// </summary>
        public WaterArt? GetWaterArt()
        {
            Bitmap? bitmap = LoadBitmap(WaterTileImageBase + imageExtension);
            Atlas? atlas = LoadAtlas(WaterTileJson);
            return bitmap is null || atlas is null || atlas.Frames.Count < 4
                ? null
                : new WaterArt(bitmap, atlas.Frames);
        }

        /// <summary>Decode width for the canvas background; the full p1 art (~2560px) is far larger than
        /// needed for a decorative backdrop, so downscaling keeps memory in check.</summary>
        private const int BackgroundDecodeWidth = 1280;

        /// <summary>Decode width for the dialog's background thumbnails - small, since many are held at once.</summary>
        private const int BackgroundThumbnailWidth = 192;

        /// <summary>
        /// Decodes the p1 background image for the given decoration id (1..17 = bgr_01..bgr_17) at
        /// canvas resolution, cached for the process lifetime. Returns null for id &lt;= 0
        /// (Blank/Random-unresolved) or a missing/unreadable file.
        /// </summary>
        public Bitmap? GetBackground(int id)
        {
            return LoadBackground(id, BackgroundDecodeWidth, _backgrounds);
        }

        /// <summary>
        /// Decodes the secondary (p2) background image for the given decoration id, or null when the
        /// background has no p2 layer (see <see cref="GetBackgroundP2Y"/>). p2 is a full-width overlay
        /// the game draws once, near the bottom of tall levels.
        /// </summary>
        public Bitmap? GetBackgroundP2(int id)
        {
            return GetBackgroundP2Y(id) <= 0 ? null : LoadBackground(id, BackgroundDecodeWidth, _backgroundsP2, "_p2");
        }

        /// <summary>
        /// Decodes a small thumbnail of the p1 background for the New Level dialog's picker, cached
        /// separately from the full-size canvas bitmaps. Returns null for id &lt;= 0 or a missing file.
        /// </summary>
        public Bitmap? GetBackgroundThumbnail(int id)
        {
            return LoadBackground(id, BackgroundThumbnailWidth, _backgroundThumbnails);
        }

        /// <remarks>
        /// Reads the image through the store's synchronous API. On single-threaded WebAssembly there is no
        /// worker thread, so a sync-over-async read (blocking on <c>ReadBytesAsync</c>) deadlocks the sole
        /// UI thread; the store instead serves the bytes from the archive it already loaded during preload.
        /// </remarks>
        private Bitmap? LoadBackground(int id, int decodeWidth, ConcurrentDictionary<int, Bitmap?> cache, string suffix = "_p1")
        {
            if (id <= 0)
            {
                return null;
            }
            if (cache.TryGetValue(id, out Bitmap? cached))
            {
                return cached;
            }

            Bitmap? bmp = null;
            try
            {
                string rel = $"images/backgrounds/bgr_{id:D2}{suffix}{imageExtension}";
                byte[] bytes = store.ReadBytes(rel);
                using MemoryStream ms = new(bytes);
                bmp = Bitmap.DecodeToWidth(ms, decodeWidth);
            }
            catch (Exception ex) when (ex is IOException or FileNotFoundException or InvalidOperationException)
            {
                bmp = null;
            }

            cache[id] = bmp;
            return bmp;
        }

        /// <summary>
        /// A small composited preview of an object's sprite, for the palette (and the candy-skin picker).
        /// Cached per (element, candy skin). <paramref name="candySkin"/> only affects candy elements.
        /// Call on the UI thread; warm non-default candy skins first with <see cref="PreloadCandySkin"/>.
        /// </summary>
        /// <param name="element">The object's XML element name.</param>
        /// <param name="candySkin">The candy skin index; ignored for non-candy elements.</param>
        /// <param name="omNomSupport">The support-platform frame index; ignored for elements other than the target.</param>
        /// <returns>The cached preview, or null when the element has no sprite or its atlas is unavailable.</returns>
        public Bitmap? GetThumbnail(string element, int candySkin = 0, int omNomSupport = 0)
        {
            string key = candySkin == 0 && omNomSupport == 0 ? element : $"{element}#c{candySkin}#s{omNomSupport}";
            if (_thumbnails.TryGetValue(key, out Bitmap? cached))
            {
                return cached;
            }

            Bitmap? thumb = BuildThumbnail(element, candySkin, omNomSupport);
            _thumbnails[key] = thumb;
            return thumb;
        }

        /// <summary>Smallest source-frame side (px) a layer must have to count as real art in a thumbnail;
        /// below this a frame is a placeholder that would only distort the crop bounds.</summary>
        private const int MinThumbnailFrameSide = 8;

        /// <summary>Bitmap side (px) for the composited vinyl thumbnail; the palette scales it down to 28 px.</summary>
        private const int VinylThumbnailPx = 64;

        /// <summary>Bitmap side for the complete conveyor palette thumbnail.</summary>
        private const int ConveyorThumbnailPx = 32;

        /// <summary>Bitmap side for the composed claw-and-short-arm palette thumbnail.</summary>
        private const int HandThumbnailPx = 32;

        /// <summary>Bitmap side for the tutorial-text "Text" palette thumbnail.</summary>
        private const int TutorialTextThumbnailPx = 40;

        private RenderTargetBitmap? BuildThumbnail(string element, int candySkin, int omNomSupport)
        {
            // The vinyl disc scales with its size and composes mirrored halves + handles, which the generic
            // centered layout can't reproduce, so render the real composited disc at its default size. Only
            // when its art is loaded, so a bundle-less host (tests) returns null like the generic path below
            // instead of allocating a render target.
            if (element == VinylGeometry.Element)
            {
                return GetSprite(element, candySkin, omNomSupport) is null
                    ? null
                    : Rendering.LevelSceneRenderer.RenderVinylThumbnail(this, VinylThumbnailPx);
            }

            if (UsesCompositedThumbnail(element))
            {
                return element == ConveyorObject.Element
                    ? GetSprite("transporter_belt", candySkin, omNomSupport) is not { Layers.Count: >= 7 }
                        ? null
                        : Rendering.ConveyorRenderer.RenderThumbnail(this, ConveyorThumbnailPx)
                    : GetSprite("hand_parts", candySkin, omNomSupport) is not { Layers.Count: >= 5 }
                        ? null
                        : Rendering.HandRenderer.RenderThumbnail(this, HandThumbnailPx);
            }

            // Tutorial text has no atlas sprite; draw the word "Text" once the tutorial art (i.e. content)
            // is present, so a bundle-less host returns null like the generic path below.
            if (element == TutorialObject.TextElement)
            {
                return GetSprite(TutorialObject.DefaultElement, candySkin, omNomSupport) is null
                    ? null
                    : Rendering.LevelSceneRenderer.RenderTutorialTextThumbnail(TutorialTextThumbnailPx);
            }

            ObjectSprite? sprite = GetSprite(element, candySkin, omNomSupport);
            if (sprite is null || sprite.Layers.Count == 0)
            {
                return null;
            }

            // Some skins pad an unused layer with a tiny placeholder frame parked in a corner (e.g. candy
            // skins whose "top" quad is a 3x3 sprite at 0,0). Folding that into the crop bounds would
            // balloon the preview and shove the real art off-center, so drop such layers from the thumbnail.
            List<SpriteLayerDraw> drawn = [with(sprite.Layers.Count)];
            foreach (SpriteLayerDraw layer in sprite.Layers)
            {
                if (layer.Frame.Frame.W >= MinThumbnailFrameSide && layer.Frame.Frame.H >= MinThumbnailFrameSide)
                {
                    drawn.Add(layer);
                }
            }
            if (drawn.Count == 0)
            {
                drawn.AddRange(sprite.Layers);
            }

            // Lay the layers out in pixel space (mapScale 1) centered at the origin, then take the union
            // of their drawn rects so the preview is cropped to the visible art.
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            for (int i = 0; i < drawn.Count; i++)
            {
                SpriteLayerDraw layer = drawn[i];
                double offsetY = SteamTubeThumbnailOffsetY(element, i, layer);
                LevelBounds d = SpritePlacement.Compute(
                    layer.Frame, 0, offsetY, sprite.Scale, mapScale: 1.0, centerOnFrame: layer.CenterOnFrame).Dest;
                minX = Math.Min(minX, d.X);
                minY = Math.Min(minY, d.Y);
                maxX = Math.Max(maxX, d.X + d.W);
                maxY = Math.Max(maxY, d.Y + d.H);
            }

            if (maxX - minX <= 0 || maxY - minY <= 0)
            {
                return null;
            }

            // Rotatable objects render on the canvas turned by their display offset (e.g. pump +90), so the
            // preview matches by rotating the art about the origin it was laid out around. The crop is taken
            // from the rotated bounds so the whole turned sprite stays framed. Same rotation sign as the
            // canvas (see LevelSceneRenderer.DrawLayer), which Avalonia's CreateRotation matches.
            double rad = (RotationTable.For(element)?.DisplayOffset ?? 0) * Math.PI / 180.0;
            (double rMinX, double rMinY, double rMaxX, double rMaxY) = RotatedBounds(minX, minY, maxX, maxY, rad);

            double w = rMaxX - rMinX, h = rMaxY - rMinY;
            const double maxDim = 32.0;
            double f = Math.Min(1.0, maxDim / Math.Max(w, h));
            PixelSize size = new(Math.Max(1, (int)Math.Ceiling(w * f)), Math.Max(1, (int)Math.Ceiling(h * f)));

            // Map a laid-out (origin-centered) point to bitmap pixels: rotate about the origin, shift the
            // rotated bounds to (0,0), then scale to fit. One pushed transform covers every layer.
            Matrix toBitmap = Matrix.CreateRotation(rad)
                * Matrix.CreateTranslation(-rMinX, -rMinY)
                * Matrix.CreateScale(f, f);

            RenderTargetBitmap rtb = new(size, new Vector(96, 96));
            using (DrawingContext ctx = rtb.CreateDrawingContext())
            using (ctx.PushTransform(toBitmap))
            {
                for (int i = 0; i < drawn.Count; i++)
                {
                    SpriteLayerDraw layer = drawn[i];
                    double offsetY = SteamTubeThumbnailOffsetY(element, i, layer);
                    SpriteLayout layout = SpritePlacement.Compute(
                        layer.Frame, 0, offsetY, sprite.Scale, mapScale: 1.0, centerOnFrame: layer.CenterOnFrame);
                    Rect src = new(layout.Source.X, layout.Source.Y, layout.Source.W, layout.Source.H);
                    Rect dst = new(layout.Dest.X, layout.Dest.Y, layout.Dest.W, layout.Dest.H);
                    ctx.DrawImage(layer.Bitmap, src, dst);
                }
            }
            return rtb;
        }

        private static bool UsesCompositedThumbnail(string element)
        {
            return element == ConveyorObject.Element || HandObject.IsHand(element);
        }

        /// <summary>Game-space layer offsets used only by the puff-free Steam Pipe thumbnail.</summary>
        private static double SteamTubeThumbnailOffsetY(
            string element,
            int layerIndex,
            SpriteLayerDraw layer)
        {
            if (element != "steamTube")
            {
                return 0;
            }

            // Body anchor 10 is top-center; valve anchor 18 sits at 27 * heightScale (3 on desktop).
            return layerIndex == 0
                ? (layer.Frame.SourceSize.H / 2.0) - layer.Frame.SpriteSource.Y
                : SteamTubeGeometry.ValveDrawOffset * SpritePlacement.MapScale;
        }

        /// <summary>The axis-aligned bounds of the rectangle (<paramref name="minX"/>,<paramref name="minY"/>)-
        /// (<paramref name="maxX"/>,<paramref name="maxY"/>) rotated by <paramref name="rad"/> radians about
        /// the origin. Returns the input unchanged when the angle is zero.</summary>
        private static (double MinX, double MinY, double MaxX, double MaxY) RotatedBounds(
            double minX, double minY, double maxX, double maxY, double rad)
        {
            if (rad == 0)
            {
                return (minX, minY, maxX, maxY);
            }
            double cos = Math.Cos(rad), sin = Math.Sin(rad);
            double rMinX = double.MaxValue, rMinY = double.MaxValue, rMaxX = double.MinValue, rMaxY = double.MinValue;
            foreach ((double px, double py) in new[] { (minX, minY), (maxX, minY), (maxX, maxY), (minX, maxY) })
            {
                double rx = (px * cos) - (py * sin);
                double ry = (px * sin) + (py * cos);
                rMinX = Math.Min(rMinX, rx);
                rMinY = Math.Min(rMinY, ry);
                rMaxX = Math.Max(rMaxX, rx);
                rMaxY = Math.Max(rMaxY, ry);
            }
            return (rMinX, rMinY, rMaxX, rMaxY);
        }

        /// <summary>Atlas holding Om Nom's sitting platforms (the target's back layer), one per frame.</summary>
        private const string SupportsAtlasJson = "images/char_supports.json";

        /// <summary>
        /// Returns the resolved sprite layers for an object element, or null when unavailable. For candy
        /// elements the layers are drawn from the given <paramref name="candySkin"/>'s atlas (resolved by
        /// quad index); for the target, the platform layer is drawn from <paramref name="omNomSupport"/>'s
        /// frame of the char_supports atlas. Both parameters are ignored for every other element.
        /// </summary>
        /// <param name="element">The object's XML element name.</param>
        /// <param name="candySkin">The candy skin index; ignored for non-candy elements.</param>
        /// <param name="omNomSupport">The support-platform frame index; ignored for elements other than the target.</param>
        /// <returns>The resolved layers, or null when unavailable.</returns>
        public ObjectSprite? GetSprite(string element, int candySkin = 0, int omNomSupport = 0)
        {
            VisualDescriptor? v = VisualDescriptorMap.For(element);
            if (v is null)
            {
                return null;
            }

            // Candy frames are addressed by quad index against the active skin's atlas; everything else
            // resolves against its own preloaded atlas by frame name (or quad, if the layer specifies one).
            bool isCandy = element is "candy" or "candyL" or "candyR";
            (Bitmap? candyBitmap, Atlas? candyAtlas) = isCandy ? LoadCandySkin(candySkin) : (null, null);

            List<SpriteLayerDraw> layers = [with(v.Layers.Count)];
            foreach (SpriteLayer layer in v.Layers)
            {
                Bitmap? bitmap = isCandy ? candyBitmap : LoadBitmap(ImagePathFor(layer));
                Atlas? atlas = isCandy ? candyAtlas : LoadAtlas(layer.AtlasJsonRelPath);
                // The target's platform is whichever char_supports frame the active support selects.
                AtlasFrame? frame = omNomSupport > 0 && layer.AtlasJsonRelPath == SupportsAtlasJson
                    ? atlas?.At(omNomSupport)
                    : atlas?.At(layer.Quad);
                if (bitmap is not null && frame is not null)
                {
                    layers.Add(new SpriteLayerDraw(bitmap, frame, layer.CenterOnFrame));
                }
            }

            List<SpriteLayerDraw> variants = [with(v.RandomBackLayers.Count)];
            foreach (SpriteLayer layer in v.RandomBackLayers)
            {
                Bitmap? bitmap = LoadBitmap(ImagePathFor(layer));
                AtlasFrame? frame = LoadAtlas(layer.AtlasJsonRelPath)?.At(layer.Quad);
                if (bitmap is not null && frame is not null)
                {
                    variants.Add(new SpriteLayerDraw(bitmap, frame, layer.CenterOnFrame));
                }
            }

            return layers.Count == 0 ? null : new ObjectSprite(layers, v.Scale, variants);
        }

        /// <summary>
        /// Returns the atlas bitmap and frame table for a candy skin, loading and caching the non-default
        /// skins (index &gt;= 1) on first use. Skin 0 uses the atlas preloaded from the candy descriptor.
        /// Safe to call off the UI thread (used to warm the picker's thumbnails).
        /// </summary>
        private (Bitmap? Bitmap, Atlas? Atlas) LoadCandySkin(int skin)
        {
            if (skin <= 0)
            {
                return (LoadBitmap(CandySkins.ResourceBase(0) + imageExtension), LoadAtlas(CandySkins.JsonPath(0)));
            }
            Bitmap? bmp = _candyBitmaps.GetOrAdd(skin, LoadCandyBitmap);
            Atlas? atlas = _candyAtlases.GetOrAdd(skin, LoadCandyAtlas);
            return (bmp, atlas);
        }

        private Bitmap? LoadCandyBitmap(int skin)
        {
            try
            {
                byte[] bytes = store.ReadBytes(CandySkins.ResourceBase(skin) + imageExtension);
                using MemoryStream ms = new(bytes);
                return new Bitmap(ms);
            }
            catch (Exception ex) when (ex is IOException or FileNotFoundException or InvalidOperationException)
            {
                return null;
            }
        }

        private Atlas? LoadCandyAtlas(int skin)
        {
            try
            {
                string json = store.ReadText(CandySkins.JsonPath(skin));
                return new Atlas(AtlasJsonLoader.ParseFrames(json));
            }
            catch (Exception ex) when (ex is IOException or FileNotFoundException or InvalidOperationException)
            {
                return null;
            }
        }

        /// <summary>
        /// Decodes and caches a candy skin's atlas without building a sprite, so callers can warm a skin
        /// off the UI thread before compositing its (UI-thread) thumbnail. No-op for skin 0.
        /// </summary>
        public void PreloadCandySkin(int skin)
        {
            _ = LoadCandySkin(skin);
        }

        /// <summary>
        /// Loads every layer of one descriptor, reporting whether the element ended up fully drawable.
        /// </summary>
        /// <param name="descriptor">Descriptor whose layers are being resolved.</param>
        /// <param name="failedPaths">Content paths already known to be unreadable, extended in place.</param>
        /// <returns><see langword="false"/> when any layer's image or atlas could not be loaded.</returns>
        /// <remarks>
        /// Catches broadly on purpose. The point is to survive whatever a stale or hand-assembled bundle
        /// turns out to contain - an absent file, a truncated image, an atlas whose JSON no longer parses -
        /// none of which should be able to stop the editor from opening. Anything caught is logged and
        /// costs only the elements that depend on it.
        /// </remarks>
        private async Task<bool> TryPreloadDescriptorAsync(VisualDescriptor descriptor, HashSet<string> failedPaths)
        {
            bool complete = true;
            foreach (SpriteLayer layer in AllLayers(descriptor))
            {
                string imagePath = layer.AtlasImageBasePath + imageExtension;
                if (failedPaths.Contains(imagePath) || failedPaths.Contains(layer.AtlasJsonRelPath))
                {
                    complete &= layer.Optional;
                    continue;
                }

                try
                {
                    if (!_bitmaps.ContainsKey(imagePath))
                    {
                        byte[] bytes = await store.ReadBytesAsync(imagePath);
                        using MemoryStream ms = new(bytes);
                        _bitmaps[imagePath] = new Bitmap(ms);
                    }
                    if (!_atlases.ContainsKey(layer.AtlasJsonRelPath))
                    {
                        string json = await store.ReadTextAsync(layer.AtlasJsonRelPath);
                        _atlases[layer.AtlasJsonRelPath] = new Atlas(AtlasJsonLoader.ParseFrames(json));
                    }
                    // Tinted here, while the cache is still single-threaded, rather than on first draw:
                    // _bitmaps is a plain dictionary that preload alone writes to, and an off-thread
                    // skin warm-up reads it concurrently with the UI thread.
                    if (layer.Tint is RopeRgba tint)
                    {
                        string tintedPath = TintedPath(imagePath, tint);
                        if (!_bitmaps.ContainsKey(tintedPath))
                        {
                            _bitmaps[tintedPath] = MultiplyTint(_bitmaps[imagePath], tint);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _ = failedPaths.Add(imagePath);
                    _ = failedPaths.Add(layer.AtlasJsonRelPath);
                    complete &= layer.Optional;
                    Console.WriteLine(
                        layer.Optional
                            ? $"[CtrDx] Optional sprite art for '{descriptor.Element}' is missing from the "
                                + $"installed content ({imagePath}); the object will draw without it.\n{ex}"
                            : $"[CtrDx] Sprite art for '{descriptor.Element}' is missing from the installed "
                                + $"content ({imagePath}); the object will be unavailable.\n{ex}");
                }
            }
            return complete;
        }

        private static IEnumerable<SpriteLayer> AllLayers(VisualDescriptor descriptor)
        {
            foreach (SpriteLayer layer in descriptor.Layers)
            {
                yield return layer;
            }
            foreach (SpriteLayer layer in descriptor.RandomBackLayers)
            {
                yield return layer;
            }
        }

        /// <summary>The cache key a layer's art is held under: the tinted copy when it asks for one.</summary>
        private string ImagePathFor(SpriteLayer layer)
        {
            string imagePath = layer.AtlasImageBasePath + imageExtension;
            return layer.Tint is RopeRgba tint ? TintedPath(imagePath, tint) : imagePath;
        }

        /// <summary>
        /// Cache key for one tinted copy of an atlas. Not a real content path - no store is ever asked
        /// for it - but it shares the bitmap cache, so it has to be a string no atlas could occupy.
        /// </summary>
        private static string TintedPath(string imagePath, RopeRgba tint)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{imagePath}#tint:{tint.R:R},{tint.G:R},{tint.B:R},{tint.A:R}");
        }

        /// <summary>
        /// A copy of an atlas with every texel multiplied by <paramref name="tint"/>, reproducing the
        /// game's <c>Image.useFullColorTint</c> - the vertex color multiplies through the texture, so a
        /// grayscale frame keeps its shading and takes the tint's hue.
        /// </summary>
        /// <remarks>
        /// Baked into a bitmap rather than applied while drawing so that every existing draw path renders
        /// a tinted layer with the same <c>DrawImage</c> call as any other. That is only affordable
        /// because the atlases tinted this way are small and few - the hat's band mask is 469x62, held
        /// once per color - and it would be the wrong trade for a full-size atlas or a color that moves.
        /// <para>
        /// The multiply is applied to premultiplied channels, which is the same answer as tinting the
        /// straight color and premultiplying afterwards: alpha is untouched and scaling commutes with it.
        /// </para>
        /// </remarks>
        private static WriteableBitmap MultiplyTint(Bitmap source, RopeRgba tint)
        {
            PixelSize size = source.PixelSize;
            int rowBytes = size.Width * 4;
            byte[] pixels = new byte[rowBytes * size.Height];

            GCHandle handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                source.CopyPixels(
                    new PixelRect(0, 0, size.Width, size.Height),
                    handle.AddrOfPinnedObject(),
                    pixels.Length,
                    rowBytes);
            }
            finally
            {
                handle.Free();
            }

            MultiplyInPlace(pixels, tint);

            WriteableBitmap target = new(size, source.Dpi, PixelFormat.Bgra8888, AlphaFormat.Premul);
            using (ILockedFramebuffer buffer = target.Lock())
            {
                // Row by row: the framebuffer's stride is the platform's to choose and need not be the
                // packed width the pixels were read back at.
                for (int y = 0; y < size.Height; y++)
                {
                    Marshal.Copy(pixels, y * rowBytes, buffer.Address + (y * buffer.RowBytes), rowBytes);
                }
            }
            return target;
        }

        /// <summary>Multiplies every BGRA texel of a packed buffer by the tint, in place.</summary>
        private static void MultiplyInPlace(byte[] pixels, RopeRgba tint)
        {
            byte[] channels = [Channel(tint.B), Channel(tint.G), Channel(tint.R), Channel(tint.A)];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Multiply(pixels[i], channels[i & 3]);
            }
        }

        /// <summary>One tint channel as a byte, clamped so a value outside 0..1 cannot wrap.</summary>
        private static byte Channel(double value)
        {
            return (byte)Math.Clamp((int)Math.Round(value * 255.0), 0, 255);
        }

        /// <summary>Multiplies two 0..255 channels, rounding the way a 0..1 multiply would.</summary>
        private static byte Multiply(byte channel, byte tint)
        {
            return (byte)(((channel * tint) + 127) / 255);
        }

        private Bitmap? LoadBitmap(string relPath)
        {
            return _bitmaps.TryGetValue(relPath, out Bitmap? bmp) ? bmp : null;
        }

        private Atlas? LoadAtlas(string relPath)
        {
            return _atlases.TryGetValue(relPath, out Atlas? atlas) ? atlas : null;
        }
    }
}
