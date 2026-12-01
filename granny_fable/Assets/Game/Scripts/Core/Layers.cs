using UnityEngine;

namespace GlukhoyMys
{
    public static class Layers
    {
        public const string EnvironmentName = "Environment";
        public const string DoorName = "Door";
        public const string InteractName = "Interact";
        public const string PlayerName = "Player";
        public const string HunterName = "Hunter";
        public const string HeldName = "Held";
        public const string DecorName = "Decor";

        public static int Environment => LayerMask.NameToLayer(EnvironmentName);
        public static int Door => LayerMask.NameToLayer(DoorName);
        public static int Interact => LayerMask.NameToLayer(InteractName);
        public static int Player => LayerMask.NameToLayer(PlayerName);
        public static int Hunter => LayerMask.NameToLayer(HunterName);
        public static int Held => LayerMask.NameToLayer(HeldName);
        public static int Decor => LayerMask.NameToLayer(DecorName);

        // What blocks sight and bullets: world and doors.
        public static int SightMask => LayerMask.GetMask(EnvironmentName, DoorName);

        // What the player's interaction ray can hit.
        public static int InteractMask => LayerMask.GetMask("Default", EnvironmentName, DoorName, InteractName, DecorName, HunterName);

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer);
        }
    }
}
