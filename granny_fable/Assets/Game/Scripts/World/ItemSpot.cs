using UnityEngine;

namespace GlukhoyMys
{
    // A place an item can spawn. Items are shuffled between spots of the same group each run.
    public class ItemSpot : MonoBehaviour
    {
        public string group;
        public string where;                        // player-facing description for the route page
        public ItemId requires = ItemId.None;       // what opens the way to this spot
        public ItemId requiresExtra = ItemId.None;  // also needed when "Больше замков" is on
    }
}
