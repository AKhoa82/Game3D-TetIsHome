using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class HouseCleaningSurfaceEditModeTests
{
    readonly List<GameObject> objects = new List<GameObject>();
    readonly Vector3 origin = new Vector3(400, 100, 400);
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    GameObject New(string name) { var go = new GameObject(name); objects.Add(go); return go; }
    HouseCleaningSpot Stain(string id, Vector3 position)
    {
        var root = New(id); root.transform.position = position;
        var spot = root.AddComponent<HouseCleaningSpot>();
        typeof(HouseCleaningSpot).GetField("spotId", Private).SetValue(spot, id);
        var dirt = GameObject.CreatePrimitive(PrimitiveType.Cube); objects.Add(dirt);
        Object.DestroyImmediate(dirt.GetComponent<Collider>());
        dirt.transform.SetParent(root.transform, false); dirt.transform.localScale = new Vector3(.2f, .01f, .2f);
        typeof(HouseCleaningSpot).GetField("dirtVisual", Private).SetValue(spot, dirt);
        return spot;
    }
    HouseCleaningSurface Table(Vector3 position, HouseCleaningSpot legacy)
    {
        var root = New("Table"); root.transform.position = position + Vector3.up * .5f;
        root.AddComponent<BoxCollider>().size = new Vector3(2, 1, 2);
        var surface = root.AddComponent<HouseCleaningSurface>();
        typeof(HouseCleaningSurface).GetField("spot", Private).SetValue(surface, legacy);
        return surface;
    }
    [TearDown] public void Cleanup()
    {
        foreach (var go in objects) if (go != null) Object.DestroyImmediate(go); objects.Clear();
    }
    [Test] public void MovedStainResolvesOnItsNewTableDespiteLegacyBinding()
    {
        var moved = Stain("wipe_01", origin + Vector3.up * 1.02f);
        var oldTable = Table(origin, moved); var newOrigin = origin + Vector3.right * 10;
        var other = Stain("wipe_02", newOrigin + new Vector3(-.6f, 1.02f, 0));
        var newTable = Table(newOrigin, other);
        moved.transform.position = newOrigin + Vector3.up * 1.02f; Physics.SyncTransforms();
        var ray = new Ray(moved.transform.position + Vector3.up * 2, Vector3.down);
        Assert.That(oldTable.Supports(moved), Is.False);
        Assert.That(newTable.Supports(moved), Is.True);
        Assert.That(newTable.TryResolve(ray, out var selected, out _)); Assert.That(selected, Is.SameAs(moved));
        Assert.That(newTable.Spot, Is.SameAs(other), "Do not overwrite the other stain's serialized binding.");
    }
    [Test] public void SameTableSelectsEachStainSeparatelyAndRejectsCleanArea()
    {
        var first = Stain("wipe_01", origin + new Vector3(-.5f, 1.02f, 0));
        var second = Stain("wipe_02", origin + new Vector3(.5f, 1.02f, 0));
        var table = Table(origin, first); Physics.SyncTransforms();
        foreach (var expected in new[] { first, second })
        {
            Assert.That(table.TryResolve(new Ray(expected.transform.position + Vector3.up, Vector3.down), out var actual, out _));
            Assert.That(actual, Is.SameAs(expected));
        }
        Assert.That(table.TryResolve(new Ray(origin + new Vector3(0, 3, .8f), Vector3.down), out _, out _), Is.False);
    }
    [Test] public void WorkPointUsesNewSupportRatherThanDistantOriginalTable()
    {
        var moved = Stain("wipe_01", origin + Vector3.up * 1.02f); Table(origin, moved);
        var next = origin + Vector3.right * 10;
        var other = Stain("wipe_02", next + new Vector3(-.6f, 1.02f, 0)); Table(next, other);
        moved.transform.position = next + Vector3.up * 1.02f; Physics.SyncTransforms();
        Vector3 player = next + Vector3.right * 1.5f;
        var work = moved.WorkPoint(player);
        Assert.That(work.x, Is.GreaterThan(next.x + .8f));
        Assert.That(Vector3.Distance(work, player + Vector3.up), Is.LessThan(.7f));
    }
}
