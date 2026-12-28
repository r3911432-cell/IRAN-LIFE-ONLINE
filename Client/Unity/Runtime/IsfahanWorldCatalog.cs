using System;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Original gameplay reference points for the Isfahan-inspired city.
    /// X/Z are approximate Unity metres with Naqsh-e Jahan at the origin
    /// and north represented by positive Z. These are not survey coordinates.
    /// </summary>
    [Serializable]
    public sealed class IsfahanLandmark
    {
        public string id;
        public string displayName;
        public string districtId;
        public float x;
        public float z;
        public float interactionRadius;

        public IsfahanLandmark(
            string id,
            string displayName,
            string districtId,
            float x,
            float z,
            float interactionRadius)
        {
            this.id = id;
            this.displayName = displayName;
            this.districtId = districtId;
            this.x = x;
            this.z = z;
            this.interactionRadius = interactionRadius;
        }
    }

    /// <summary>
    /// Stable Isfahan district/landmark IDs for missions, map markers,
    /// scene streaming and service placement.
    /// </summary>
    public static class IsfahanWorldCatalog
    {
        public const string WorldId = "main"; // Existing shared server world, now designated as Isfahan.
        public const float SuggestedStreamingCellSize = 256f;

        private static readonly IsfahanLandmark[] LandmarkDefinitions =
        {
            new IsfahanLandmark("naqsh_e_jahan", "Naqsh-e Jahan Square", "historic_core", 0f, 0f, 90f),
            new IsfahanLandmark("qeysarieh_gate", "Qeysarieh Gate", "grand_bazaar", 0f, 255f, 18f),
            new IsfahanLandmark("ali_qapu", "Ali Qapu Palace", "historic_core", -92f, 0f, 22f),
            new IsfahanLandmark("sheikh_lotfollah", "Sheikh Lotfollah Mosque", "historic_core", 92f, 0f, 22f),
            new IsfahanLandmark("imam_mosque", "Imam Mosque", "historic_core", 0f, -92f, 28f),
            new IsfahanLandmark("atiq_square", "Atiq Square", "old_city", 420f, 760f, 55f),
            new IsfahanLandmark("jameh_mosque", "Jameh Mosque", "old_city", 560f, 930f, 35f),
            new IsfahanLandmark("chehel_sotoun", "Chehel Sotoun", "chaharbagh", -190f, -270f, 28f),
            new IsfahanLandmark("chaharbagh_avenue", "Chaharbagh Avenue", "chaharbagh", -30f, -690f, 75f),
            new IsfahanLandmark("si_o_se_pol", "Si-o-se-pol", "riverfront", 20f, -1320f, 35f),
            new IsfahanLandmark("jolfa_vank", "Vank Cathedral / Jolfa", "jolfa", -250f, -1900f, 40f),
            new IsfahanLandmark("khaju_bridge", "Khaju Bridge", "riverfront", 850f, -1450f, 35f),
            new IsfahanLandmark("sofeh_foothills", "Sofeh Foothills", "south_isfahan", -500f, -3900f, 100f),
            new IsfahanLandmark("isfahan_airport", "Isfahan Airport Ground Terminal", "airport_edge", 0f, -100f, 60f)
        };

        public static IsfahanLandmark[] GetLandmarks()
        {
            // Return a copy so callers cannot mutate the shared catalogue.
            return (IsfahanLandmark[])LandmarkDefinitions.Clone();
        }

        public static bool TryGetLandmark(string id, out IsfahanLandmark landmark)
        {
            if (!string.IsNullOrEmpty(id))
            {
                for (var index = 0; index < LandmarkDefinitions.Length; index++)
                {
                    if (string.Equals(
                        LandmarkDefinitions[index].id,
                        id,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        landmark = LandmarkDefinitions[index];
                        return true;
                    }
                }
            }

            landmark = null;
            return false;
        }
    }
}
