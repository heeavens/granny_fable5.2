using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace GlukhoyMys
{
    // Rotates its own transform around Y. The transform sits on the hinge.
    public class Door : Interactable
    {
        public static readonly List<Door> All = new List<Door>();

        public float openAngle = 96f;
        public float leafSign = 1f;      // +1: leaf extends along local +X, -1: along -X
        public int fixedSwing;           // 0 swings away from whoever opens it, +1/-1 forces a side
        public float speed = 2.6f;
        public bool locked;
        public ItemId requiredKey = ItemId.None;
        public bool consumeKey = true;
        public string lockedMessage;
        public bool aiCanOpen = true;
        public string openSfx = "door_open";
        public string closeSfx = "door_close";
        public float noise = 5f;
        public NavMeshObstacle obstacle;
        public string blockedMessage = "Дверь держит что-то ещё";

        // Extra locks (see ExtraLock) that must come off before the door moves.
        public int Blockers { get; set; }

        Quaternion closedRotation;
        Vector3 closedForward;
        Collider leaf;
        float angle, target;
        float rattleUntil;

        public bool IsOpen => Mathf.Abs(target) > 1f;
        public Vector3 Center => leaf != null ? leaf.bounds.center : transform.position;
        public bool IsMoving => Mathf.Abs(angle - target) > 0.5f;
        public event System.Action<Door> Unlocked;

        void Awake()
        {
            closedRotation = transform.localRotation;
            closedForward = transform.forward;
            leaf = GetComponent<Collider>();
            if (obstacle != null) obstacle.enabled = locked;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public override string Prompt(PlayerInteraction player)
        {
            if (Blockers > 0) return blockedMessage;
            if (locked)
            {
                if (requiredKey != ItemId.None && player.Holding(requiredKey)) return Texts.Unlock;
                if (!string.IsNullOrEmpty(lockedMessage)) return lockedMessage;
                return requiredKey == ItemId.None ? Texts.Locked : $"{Texts.Locked}. {Texts.ItemNeed(requiredKey)}";
            }
            return IsOpen ? Texts.Close : Texts.Open;
        }

        public override void Interact(PlayerInteraction player)
        {
            if (Blockers > 0)
            {
                Rattle();
                return;
            }
            if (locked)
            {
                if (requiredKey != ItemId.None && player.Holding(requiredKey))
                {
                    Unlock();
                    if (consumeKey) player.ConsumeHeld();
                    Sfx.PlayAt("door_unlock", transform.position, 1f, 2f, 16f);
                    NoiseSystem.Emit(transform.position, 4f);
                }
                else Rattle();
                return;
            }
            Toggle(player.transform.position, true);
        }

        void Rattle()
        {
            if (Time.time < rattleUntil) return;
            rattleUntil = Time.time + 0.8f;
            Sfx.PlayAt("door_locked", transform.position, 0.9f, 2f, 16f);
            NoiseSystem.Emit(transform.position, 5f);
        }

        public void Unlock()
        {
            if (!locked) return;
            locked = false;
            if (obstacle != null) obstacle.enabled = false;
            Unlocked?.Invoke(this);
        }

        public void Toggle(Vector3 openerPosition, bool byPlayer)
        {
            if (IsOpen) Close(byPlayer);
            else Open(openerPosition, byPlayer);
        }

        public void Open(Vector3 openerPosition, bool byPlayer)
        {
            if (locked || Blockers > 0 || IsOpen) return;
            float side = Vector3.Dot(openerPosition - transform.position, closedForward) >= 0f ? 1f : -1f;
            float sign = fixedSwing != 0 ? fixedSwing : side * leafSign;
            target = openAngle * sign;
            Sfx.PlayAt(openSfx, transform.position, 0.8f, 2f, 18f);
            if (byPlayer) NoiseSystem.Emit(transform.position, noise);
        }

        public void Close(bool byPlayer)
        {
            if (!IsOpen) return;
            target = 0f;
            Sfx.PlayAt(closeSfx, transform.position, 0.7f, 2f, 18f);
            if (byPlayer) NoiseSystem.Emit(transform.position, noise * 0.8f);
        }

        public void SnapClosed()
        {
            angle = target = 0f;
            transform.localRotation = closedRotation;
        }

        void Update()
        {
            if (Mathf.Approximately(angle, target)) return;
            angle = Ease.Damp(angle, target, speed * 2.2f, Time.deltaTime);
            if (Mathf.Abs(angle - target) < 0.15f) angle = target;
            transform.localRotation = closedRotation * Quaternion.Euler(0f, angle, 0f);
        }
    }
}
