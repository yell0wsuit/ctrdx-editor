using Avalonia;

using CtrDxEditor.Core.Descriptors;
using CtrDxEditor.Core.Document;
using CtrDxEditor.Core.Editing;
using CtrDxEditor.Core.Geometry;
using CtrDxEditor.Rendering;

using Xunit;

namespace CtrDxEditor.Tests
{
    /// <summary>Tests palette placement behavior on the editor canvas.</summary>
    [Collection(LevelCanvasTestGroup.Name)]
    public class LevelCanvasPlacementTests
    {
        /// <summary>Verifies click placement reports success so the host can return keyboard focus to the canvas.</summary>
        [Fact]
        public void AddAtCenterReturnsTrueWhenObjectIsPlaced()
        {
            LevelCanvas canvas = new()
            {
                Document = LevelDocument.CreateNew(new LevelSettings(640, 480, 1.0f, false, false)),
                PlaceAt = (_, x, y) => Placement.CreateObject(DescriptorTable.CtrObjects.For("star")!, x, y),
            };

            bool placed = canvas.AddAtCenter("star");

            Assert.True(placed);
        }

        /// <summary>Verifies drag placement reports success so the host can return keyboard focus to the canvas.</summary>
        [Fact]
        public void DropElementReturnsTrueWhenObjectIsPlaced()
        {
            LevelCanvas canvas = new()
            {
                Document = LevelDocument.CreateNew(new LevelSettings(640, 480, 1.0f, false, false)),
                View = ViewTransform.Identity,
                PlaceAt = (_, x, y) => Placement.CreateObject(DescriptorTable.CtrObjects.For("star")!, x, y),
            };

            bool placed = canvas.DropElement("star", new Point(10, 20));

            Assert.True(placed);
        }

        /// <summary>Adding an ant conveyor from the palette carries the editable path defaults onto the canvas.</summary>
        [Fact]
        public void AddAtCenterPlacesAntConveyorWithPathDefaults()
        {
            LevelObject? created = null;
            LevelCanvas canvas = new()
            {
                Document = LevelDocument.CreateNew(new LevelSettings(640, 480, 1.0f, false, false)),
                PlaceAt = (_, x, y) => created = Placement.CreateObject(
                    DescriptorTable.CtrObjects.For(AntPath.Element)!, x, y),
            };

            Assert.True(canvas.AddAtCenter(AntPath.Element));
            Assert.NotNull(created);
            Assert.Equal(AntPath.DefaultPath, created!.GetAttr("path"));
            Assert.Equal(AntPath.DefaultMoveSpeed, created.GetAttr("moveSpeed"));
        }

        /// <summary>Placing a bamboo tube yields a <c>pipe</c> object carrying the default angle.</summary>
        [Fact]
        public void AddAtCenterPlacesBambooTubeWithDefaultAngle()
        {
            LevelObject? created = null;
            LevelCanvas canvas = new()
            {
                Document = LevelDocument.CreateNew(new LevelSettings(640, 480, 1.0f, false, false)),
                PlaceAt = (_, x, y) => created = Placement.CreateObject(
                    DescriptorTable.CtrObjects.For("pipe")!, x, y),
            };

            Assert.True(canvas.AddAtCenter("pipe"));
            Assert.NotNull(created);
            Assert.Equal("pipe", created!.Type);
            Assert.Equal("0", created.GetAttr("angle"));
        }

        /// <summary>Snapping uses the canvas grid size, ignoring the gridSize stored in the level XML.</summary>
        [Fact]
        public void DropSnapsToCanvasGridNotXmlGrid()
        {
            (int X, int Y)? placedAt = null;
            LevelCanvas canvas = new()
            {
                // CreateNew writes gridSize="32" into the XML; the canvas says 10.
                Document = LevelDocument.CreateNew(new LevelSettings(640, 480, 1.0f, false, false)),
                View = ViewTransform.Identity,
                SnapEnabled = true,
                GridSize = 10,
                PlaceAt = (_, x, y) =>
                {
                    placedAt = (x, y);
                    return Placement.CreateObject(DescriptorTable.CtrObjects.For("star")!, x, y);
                },
            };

            Assert.True(canvas.DropElement("star", new Point(13, 27)));

            Assert.Equal((10, 30), placedAt);
        }

        /// <summary>A 1-unit grid snaps to whole units.</summary>
        [Fact]
        public void GridOfOneSnapsToWholeUnits()
        {
            (int X, int Y)? placedAt = null;
            LevelCanvas canvas = new()
            {
                Document = LevelDocument.CreateNew(new LevelSettings(640, 480, 1.0f, false, false)),
                View = ViewTransform.Identity,
                SnapEnabled = true,
                GridSize = 1,
                PlaceAt = (_, x, y) =>
                {
                    placedAt = (x, y);
                    return Placement.CreateObject(DescriptorTable.CtrObjects.For("star")!, x, y);
                },
            };

            Assert.True(canvas.DropElement("star", new Point(13.4, 27.6)));

            Assert.Equal((13, 28), placedAt);
        }
    }
}
