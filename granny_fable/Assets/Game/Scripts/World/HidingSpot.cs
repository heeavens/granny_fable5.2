using System.Collections.Generic;
using UnityEngine;

namespace GlukhoyMys
{
    public class HidingSpot : Interactable
    {
        public static readonly List<HidingSpot> All = new List<HidingSpot>();

        public Transform insidePoint;   // camera pose while hidden
        public Transform exitPoint;     // where the body stands after leaving
        public Door[] doors;
        public float lookLimit = 55f;
        public string enterSfx = "wardrobe_open";
        public string exitSfx = "wardrobe_close";

        public bool Occupied { get; set; }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public override string Prompt(PlayerInteraction player) => Occupied ? Texts.LeaveHide : Texts.Hide;

        public override void Interact(PlayerInteraction player)
        {
            if (Occupied) player.Controller.LeaveHiding();
            else player.Controller.EnterHiding(this);
        }

        public void SetDoors(bool open)
        {
            if (doors == null) return;
            foreach (var d in doors)
            {
                if (d == null) continue;
                if (open) d.Open(exitPoint.position, false);
                else d.Close(false);
            }
        }
    }
}
