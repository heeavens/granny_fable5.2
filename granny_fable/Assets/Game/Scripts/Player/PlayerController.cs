using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GlukhoyMys
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Rig")]
        public Transform head;       // pitch pivot at eye height
        public Camera cam;           // child of head: bob, shake, cutscene offsets
        public Light flashlight;

        [Header("Movement")]
        public float walkSpeed = 2.5f;
        public float sprintSpeed = 4.5f;
        public float crouchSpeed = 1.25f;
        public float standHeight = 1.75f;
        public float crouchHeight = 1.0f;
        public float standEye = 1.6f;
        public float crouchEye = 0.8f;

        [Header("Noise")]
        public float walkNoise = 4.5f;
        public float sprintNoise = 11f;

        [Header("Feel")]
        public float bobWalk = 0.032f;
        public float bobSprint = 0.058f;
        public float shakeAmount = 0.06f;

        // Fired the moment the player starts climbing into a hiding place.
        public static event System.Action<HidingSpot> Hid;

        // Movement override for automated checks; zero means keyboard.
        [HideInInspector] public Vector2 debugMove;
        [HideInInspector] public bool debugSprint;

        // Cutscene overrides, driven by GameManager.
        [HideInInspector] public Vector3 extraOffset;
        [HideInInspector] public Vector3 extraEuler;

        CharacterController body;
        float yaw, pitch;
        Vector3 planar;
        float vertical;
        float eye;
        float bobPhase, stepAccum, trauma, bobWeight;
        bool crouching, crouchToggle;
        HidingSpot hiding;
        bool hideTransition;
        float hideCenterYaw;
        float flashBase;
        float flashFlicker;

        public bool Frozen { get; set; }
        public bool IsCrouching => crouching;
        public bool IsSprinting { get; private set; }
        public bool IsMoving => planar.sqrMagnitude > 0.09f;
        public bool IsHidden => hiding != null;
        public HidingSpot CurrentHiding => hiding;
        public float LastHideTime { get; private set; } = -100f;
        public bool FlashlightOn => flashlight != null && flashlight.enabled;
        public Vector3 EyePosition => head.position;
        public Vector3 ChestPosition => transform.position + Vector3.up * (crouching ? 0.55f : 1.1f);
        public float Yaw => yaw;
        public float Pitch => pitch;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            eye = standEye;
            yaw = transform.eulerAngles.y;
            if (flashlight != null)
            {
                flashBase = flashlight.intensity;
                flashlight.enabled = false;
            }
        }

        void Update()
        {
            var gm = GameManager.I;
            bool playing = gm != null && gm.State == GameState.Playing && !Frozen;
            if (playing)
            {
                Look();
                if (hiding == null) Move();
                else HiddenUpdate();
                HandleFlashlight();
            }
            else
            {
                planar = Vector3.zero;
                IsSprinting = false;
            }
            ApplyCamera();
        }

        void Look()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 delta = mouse.delta.ReadValue() * (0.075f * GameSettings.Sensitivity);
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, -82f, 82f);
            if (hiding != null && !hideTransition)
            {
                float rel = Mathf.DeltaAngle(hideCenterYaw, yaw);
                rel = Mathf.Clamp(rel, -hiding.lookLimit, hiding.lookLimit);
                yaw = hideCenterYaw + rel;
                pitch = Mathf.Clamp(pitch, -30f, 30f);
            }
        }

        void Move()
        {
            var kb = Keyboard.current;
            float dt = Time.deltaTime;

            Vector2 input = Vector2.zero;
            bool sprintKey = false;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;
                if (kb.cKey.wasPressedThisFrame) crouchToggle = !crouchToggle;
                sprintKey = kb.leftShiftKey.isPressed;
            }
            if (debugMove != Vector2.zero)
            {
                input = debugMove;
                sprintKey = debugSprint;
            }
            input = Vector2.ClampMagnitude(input, 1f);

            bool wantCrouch = crouchToggle || (kb != null && kb.leftCtrlKey.isPressed);
            if (crouching && !wantCrouch && !HasHeadroom()) wantCrouch = true;
            crouching = wantCrouch;

            IsSprinting = !crouching && sprintKey && input.y > 0.1f;
            float speed = crouching ? crouchSpeed : IsSprinting ? sprintSpeed : walkSpeed;

            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 wish = (transform.right * input.x + transform.forward * input.y) * speed;
            planar = Ease.Damp(planar, wish, 11f, dt);

            if (body.isGrounded && vertical < 0f) vertical = -2f;
            else vertical -= 22f * dt;

            float targetHeight = crouching ? crouchHeight : standHeight;
            if (!Mathf.Approximately(body.height, targetHeight))
            {
                body.height = Mathf.MoveTowards(body.height, targetHeight, 3.5f * dt);
                body.center = new Vector3(0f, body.height * 0.5f, 0f);
            }

            body.Move((planar + Vector3.up * vertical) * dt);

            float moved = new Vector3(body.velocity.x, 0f, body.velocity.z).magnitude;
            if (body.isGrounded && moved > 0.25f)
            {
                stepAccum += moved * dt;
                float stride = IsSprinting ? 1.05f : crouching ? 0.62f : 0.78f;
                if (stepAccum >= stride)
                {
                    stepAccum = 0f;
                    Footstep();
                }
            }
            else if (moved < 0.1f) stepAccum = Mathf.Min(stepAccum, 0.4f);
        }

        bool HasHeadroom()
        {
            Vector3 origin = transform.position + Vector3.up * (crouchHeight - 0.25f);
            return !Physics.SphereCast(origin, 0.25f, Vector3.up, out _, standHeight - crouchHeight + 0.05f,
                Layers.SightMask, QueryTriggerInteraction.Ignore);
        }

        void Footstep()
        {
            string key = "step_wood";
            if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var hit, 1.2f,
                    LayerMask.GetMask(Layers.EnvironmentName), QueryTriggerInteraction.Ignore))
            {
                var surface = hit.collider.GetComponentInParent<Surface>();
                if (surface != null)
                    key = surface.kind == SurfaceKind.Stone ? "step_stone" : surface.kind == SurfaceKind.Gravel ? "step_gravel" : "step_wood";
            }
            float volume = crouching ? 0.14f : IsSprinting ? 0.85f : 0.42f;
            Sfx.Play(key, volume, 0.08f);
            if (!crouching) NoiseSystem.Emit(transform.position, IsSprinting ? sprintNoise : walkNoise);
        }

        void HiddenUpdate()
        {
            planar = Vector3.zero;
            IsSprinting = false;
            if (hideTransition) return;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        void HandleFlashlight()
        {
            if (flashlight == null) return;
            var kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame)
            {
                flashlight.enabled = !flashlight.enabled;
                Sfx.Play("ui_click", 0.6f);
            }
            if (flashlight.enabled)
            {
                if (Random.value < 0.25f * Time.deltaTime) flashFlicker = 1f;
                flashFlicker = Mathf.MoveTowards(flashFlicker, 0f, Time.deltaTime * 6f);
                flashlight.intensity = flashBase * (1f - 0.6f * flashFlicker * Mathf.PerlinNoise(Time.time * 40f, 0f));
            }
        }

        void ApplyCamera()
        {
            float dt = Time.deltaTime;
            float targetEye = hiding != null ? eye : crouching ? crouchEye : standEye;
            eye = Ease.Damp(eye, targetEye, 9f, dt);
            head.localPosition = new Vector3(0f, eye, 0f);
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            if (hiding == null || hideTransition) transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            float speed = planar.magnitude;
            float speedN = Mathf.Clamp01(speed / sprintSpeed);
            bobWeight = Ease.Damp(bobWeight, speed > 0.3f && GameSettings.HeadBob ? 1f : 0f, 8f, dt);
            float stride = IsSprinting ? 1.05f : crouching ? 0.62f : 0.78f;
            bobPhase += speed * dt * Mathf.PI / stride;
            float amp = Mathf.Lerp(bobWalk, bobSprint, speedN) * bobWeight * (crouching ? 0.6f : 1f);
            Vector3 offset = new Vector3(Mathf.Cos(bobPhase) * amp * 0.7f, Mathf.Abs(Mathf.Sin(bobPhase)) * -amp, 0f);
            offset.y += Mathf.Sin(Time.time * 1.5f) * 0.005f;
            float roll = Mathf.Cos(bobPhase) * amp * 22f;

            trauma = Mathf.MoveTowards(trauma, 0f, dt * 1.3f);
            float shake = trauma * trauma;
            if (shake > 0.0001f)
            {
                float t = Time.unscaledTime * 28f;
                offset += new Vector3(Mathf.PerlinNoise(t, 1f) - 0.5f, Mathf.PerlinNoise(t, 7f) - 0.5f, 0f) * (shakeAmount * shake * 2f);
                roll += (Mathf.PerlinNoise(t, 13f) - 0.5f) * 9f * shake;
            }

            cam.transform.localPosition = offset + extraOffset;
            cam.transform.localRotation = Quaternion.Euler(extraEuler.x, extraEuler.y, roll + extraEuler.z);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Hid = null;

        public void AddTrauma(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        public void Teleport(Vector3 position, float yawDegrees)
        {
            StopAllCoroutines();
            if (hiding != null)
            {
                hiding.Occupied = false;
                hiding = null;
            }
            hideTransition = false;
            body.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
            body.height = standHeight;
            body.center = new Vector3(0f, standHeight * 0.5f, 0f);
            body.enabled = true;
            yaw = yawDegrees;
            pitch = 0f;
            crouching = crouchToggle = false;
            eye = standEye;
            planar = Vector3.zero;
            vertical = 0f;
        }

        public void SetLook(float yawDegrees, float pitchDegrees)
        {
            yaw = yawDegrees;
            pitch = pitchDegrees;
        }

        // Smoothly turn the view toward a world point (used when caught).
        public void LookToward(Vector3 worldPoint, float sharpness)
        {
            Vector3 to = worldPoint - head.position;
            if (to.sqrMagnitude < 0.0001f) return;
            float wantYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float wantPitch = -Mathf.Asin(Mathf.Clamp(to.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
            float k = 1f - Mathf.Exp(-sharpness * Time.unscaledDeltaTime);
            yaw = Mathf.LerpAngle(yaw, wantYaw, k);
            pitch = Mathf.Lerp(pitch, wantPitch, k);
        }

        public void EnterHiding(HidingSpot spot)
        {
            if (hiding != null || hideTransition || spot.Occupied) return;
            hiding = spot;
            spot.Occupied = true;
            LastHideTime = Time.time;
            Hid?.Invoke(spot);
            StartCoroutine(HideRoutine(spot, true));
        }

        public void LeaveHiding()
        {
            if (hiding == null || hideTransition) return;
            StartCoroutine(HideRoutine(hiding, false));
        }

        IEnumerator HideRoutine(HidingSpot spot, bool entering)
        {
            hideTransition = true;
            body.enabled = false;
            Sfx.PlayAt(entering ? spot.enterSfx : spot.exitSfx, spot.transform.position, 0.6f, 1.5f, 12f);
            NoiseSystem.Emit(spot.transform.position, 2f);
            spot.SetDoors(true);

            Vector3 fromPos = transform.position;
            float fromYaw = yaw, fromPitch = pitch, fromEye = eye;
            Vector3 toPos;
            float toYaw, toEye;
            if (entering)
            {
                // Put the eye exactly on the inside point.
                toEye = Mathf.Min(standEye, Mathf.Max(0.2f, spot.insidePoint.position.y - spot.exitPoint.position.y));
                toPos = spot.insidePoint.position - Vector3.up * toEye;
                toYaw = spot.insidePoint.eulerAngles.y;
            }
            else
            {
                toEye = standEye;
                toPos = spot.exitPoint.position;
                toYaw = spot.exitPoint.eulerAngles.y;
            }

            yield return new WaitForSeconds(0.18f);
            yield return Ease.Tween(0.45f, t =>
            {
                transform.position = Vector3.Lerp(fromPos, toPos, t);
                yaw = Mathf.LerpAngle(fromYaw, toYaw, t);
                pitch = Mathf.Lerp(fromPitch, 0f, t);
                eye = Mathf.Lerp(fromEye, toEye, t);
            }, Ease.InOutCubic, false);

            spot.SetDoors(false);
            if (entering)
            {
                hideCenterYaw = toYaw;
                crouching = crouchToggle = false;
            }
            else
            {
                spot.Occupied = false;
                hiding = null;
                body.height = standHeight;
                body.center = new Vector3(0f, standHeight * 0.5f, 0f);
                body.enabled = true;
            }
            hideTransition = false;
        }
    }
}
