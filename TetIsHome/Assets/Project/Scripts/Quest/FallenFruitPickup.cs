using UnityEngine;

/// <summary>Mot qua quyt roi tren dat (nhiem vu phu "Gio quyt bi do").</summary>
public class FallenFruitPickup : Interactable
{
    private static Material fruitMaterial;
    private static Material leafMaterial;

    public static GameObject Create(Vector3 ground, Transform parent)
    {
        var root = new GameObject("Qua quyt roi");
        root.transform.SetParent(parent, false);
        root.transform.position = ground;
        root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        // Vung bam lon hon qua de ngam de nhat (tia nhin giua man hinh)
        var hitbox = root.AddComponent<SphereCollider>();
        hitbox.center = new Vector3(0f, 0.12f, 0f);
        hitbox.radius = 0.2f;

        var fruit = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        fruit.name = "Qua";
        Object.Destroy(fruit.GetComponent<Collider>());
        fruit.transform.SetParent(root.transform, false);
        fruit.transform.localPosition = new Vector3(0f, 0.065f, 0f);
        fruit.transform.localScale = new Vector3(0.14f, 0.12f, 0.14f);
        fruit.GetComponent<Renderer>().sharedMaterial = FruitMaterial();

        var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leaf.name = "La";
        Object.Destroy(leaf.GetComponent<Collider>());
        leaf.transform.SetParent(root.transform, false);
        leaf.transform.localPosition = new Vector3(0.025f, 0.13f, 0f);
        leaf.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
        leaf.transform.localScale = new Vector3(0.06f, 0.008f, 0.03f);
        leaf.GetComponent<Renderer>().sharedMaterial = LeafMaterial();

        root.AddComponent<FallenFruitPickup>();
        return root;
    }

    private static Material FruitMaterial()
    {
        if (fruitMaterial == null)
            fruitMaterial = MakeMaterial(new Color(1f, 0.55f, 0.08f));
        return fruitMaterial;
    }

    private static Material LeafMaterial()
    {
        if (leafMaterial == null)
            leafMaterial = MakeMaterial(new Color(0.18f, 0.5f, 0.16f));
        return leafMaterial;
    }

    private static Material MakeMaterial(Color color)
    {
        var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var material = new Material(temp.GetComponent<Renderer>().sharedMaterial) { color = color };
        Object.Destroy(temp);
        return material;
    }

    public override string GetPrompt() => "Nhặt quả quýt rơi";

    public override void Interact(GameObject player)
    {
        if (player == null || !isActiveAndEnabled || FallenFruitSpawner.NeededFruits() <= 0)
            return;

        if (InventoryManager.Instance.Add(SideQuests.TraiCayItem, 1, "Quả quýt") == 1)
            Destroy(gameObject);
    }
}
