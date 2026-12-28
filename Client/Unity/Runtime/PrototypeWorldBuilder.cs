using UnityEngine;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Creates a tiny original greybox test area at runtime.
    /// Replace these primitives with original or properly licensed assets later.
    /// </summary>
    public sealed class PrototypeWorldBuilder : MonoBehaviour
    {
        [SerializeField] private int blockCount = 8;
        [SerializeField] private float blockSpacing = 18f;
        [SerializeField] private bool createVehicle = true;

        public void Configure(int requestedBlockCount, float requestedBlockSpacing, bool includeVehicle)
        {
            blockCount = Mathf.Clamp(requestedBlockCount, 0, 64);
            blockSpacing = Mathf.Max(8f, requestedBlockSpacing);
            createVehicle = includeVehicle;
        }

        private void Start()
        {
            BuildGround();
            BuildRoads();
            BuildBlocks();
            if (createVehicle) BuildVehiclePlaceholder();
        }

        private void BuildGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Prototype_Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(28f, 1f, 28f);
        }

        private void BuildRoads()
        {
            var asphalt = new Color(0.16f, 0.17f, 0.18f);
            CreateBox("Road_EastWest_Main", new Vector3(0f, 0.03f, 0f),
                new Vector3(250f, 0.06f, 9f), asphalt);
            CreateBox("Road_NorthSouth_Main", new Vector3(0f, 0.04f, 0f),
                new Vector3(9f, 0.07f, 250f), asphalt);

            // Temporary navigable grid for the job/mission prototype coordinates.
            // Replace this blockout network with licensed Isfahan road meshes later.
            for (var offset = -105; offset <= 105; offset += 35)
            {
                if (offset == 0)
                {
                    continue;
                }

                CreateBox("Road_EastWest_" + offset,
                    new Vector3(0f, 0.025f, offset),
                    new Vector3(250f, 0.05f, 5f), asphalt);
                CreateBox("Road_NorthSouth_" + offset,
                    new Vector3(offset, 0.025f, 0f),
                    new Vector3(5f, 0.05f, 250f), asphalt);
            }
        }

        private void BuildBlocks()
        {
            for (var i = 0; i < blockCount; i++)
            {
                var side = i % 4;
                var ring = 1 + (i / 4);
                var x = (side == 0 ? -1f : side == 1 ? 1f : 0f) * ring * blockSpacing;
                var z = (side == 2 ? -1f : side == 3 ? 1f : 0f) * ring * blockSpacing;
                var height = 5f + (i % 3) * 2.5f;
                CreateBox("Test_Building_" + (i + 1),
                    new Vector3(x, height * 0.5f, z),
                    new Vector3(10f, height, 12f),
                    new Color(0.42f, 0.43f, 0.45f));
            }
        }

        private void BuildVehiclePlaceholder()
        {
            var vehicle = CreateBox("Vehicle_Prototype",
                new Vector3(5f, 0.8f, 7f),
                new Vector3(2.2f, 1.2f, 4.2f),
                new Color(0.12f, 0.32f, 0.58f));
            vehicle.AddComponent<Rigidbody>().mass = 1100f;
            vehicle.AddComponent<PrototypeVehicleController>();
        }

        private static GameObject CreateBox(string objectName, Vector3 position,
            Vector3 scale, Color color)
        {
            var item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name = objectName;
            item.transform.position = position;
            item.transform.localScale = scale;
            var renderer = item.GetComponent<Renderer>();
            if (renderer != null)
            {
                var material = new Material(Shader.Find("Standard"));
                material.color = color;
                renderer.material = material;
            }
            return item;
        }
    }
}