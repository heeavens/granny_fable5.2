using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace GlukhoyMys
{
    public enum HunterKind { Keeper, Wife }
    public enum HunterState { Dormant, Patrol, Suspicious, Investigate, Chase, Search, CheckSpot, Attack, Stunned }

    // Ефим hunts by ear and barely sees; Агата hardly hears but sees far wherever there is light.
    // A hunter only knows what it saw or heard: walls and floors muffle noise, a noise is placed with an
    // error that grows with distance, and a hidden player is found only if seen climbing in (or by bad luck).
    [RequireComponent(typeof(NavMeshAgent))]
    public class HunterAI : MonoBehaviour
    {
        public static readonly List<HunterAI> All = new List<HunterAI>();

        public HunterKind kind;
        public RigAnimator rig;
        public Transform eye;
        public Transform homePoint;
        public Transform[] patrolPoints;
        public Light carriedLight;

        [Header("Voice")]
        public string loopKey;
        public string alertKey;
        public string idleKey;
        public string stepKey = "hunter_step";
        public float stepVolume = 0.9f;
        public float stepRange = 22f;

        const float CatchReach = 1.25f;
        const float SuspicionLevel = 0.4f;

        NavMeshAgent agent;
        AudioSource voiceLoop;
        Vector3 lastSeenPos, lastSeenVel, chaseTarget, prevPlayerPos;
        float lastSeen = -100f, lastHeard = -100f, lastLead = -100f, leadStrength;
        float awareness;
        float stateTimer, waitTimer, stunTimer, repathTimer, idleVoiceTimer, doorTimer, reactTimer, attackTimer, reattachTimer;
        int lastPatrol = -1, prevPatrol = -1, spotsToCheck;
        HidingSpot spotTarget, catchSpot;
        bool spotCertain, spotWillCatch, catchSent, urgent, canSee;
        readonly List<HidingSpot> checkedSpots = new List<HidingSpot>();

        public HunterState State { get; private set; } = HunterState.Dormant;
        public Vector3 EyePosition => eye != null ? eye.position : transform.position + Vector3.up * 1.6f;
        public bool IsHunting => State == HunterState.Chase || State == HunterState.Attack || (State == HunterState.CheckSpot && spotCertain);
        public bool IsSearching => State == HunterState.Investigate || State == HunterState.Search || State == HunterState.CheckSpot || State == HunterState.Suspicious;
        public float Awareness => awareness;
        public bool CanSeePlayer => canSee;

        bool IsKeeper => kind == HunterKind.Keeper;
        static GameSettings.HunterTuning Tune => GameSettings.Tune;
        static float SpeedMul => Tune.speed * (1f + 0.03f * Mathf.Max(0, (GameManager.I != null ? GameManager.I.Night : 1) - 1));
        float WalkSpeed => (IsKeeper ? 1.3f : 1.4f) * SpeedMul;
        float ChaseSpeed => (IsKeeper ? 3.0f : 3.2f) * SpeedMul;
        float Fov => IsKeeper ? 70f : 100f;
        float HearingMul => (IsKeeper ? 1f : 0.3f) * Tune.hearing;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (rig != null) rig.OnFootstep += Footstep;
        }

        void OnEnable()
        {
            All.Add(this);
            NoiseSystem.OnNoise += OnNoise;
            PlayerController.Hid += OnPlayerHid;
        }

        void OnDisable()
        {
            All.Remove(this);
            NoiseSystem.OnNoise -= OnNoise;
            PlayerController.Hid -= OnPlayerHid;
        }

        void Start()
        {
            // The agent ships disabled: NavMeshSurface registers the navmesh in OnEnable, which in a
            // player build happens after native components load. Enabling here places it cleanly.
            agent.enabled = true;
            if (!string.IsNullOrEmpty(loopKey))
                voiceLoop = Sfx.CreateLoop(loopKey, eye != null ? eye : transform, 0.55f, true, 1.5f, IsKeeper ? 11f : 16f, SfxBus.Voice);
            idleVoiceTimer = Random.Range(8f, 20f);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || gm.Player == null) return;
            if (gm.State != GameState.Playing)
            {
                if (agent.isOnNavMesh) agent.isStopped = true;
                if (rig != null) rig.Speed = 0f;
                if (voiceLoop != null) voiceLoop.volume = Mathf.MoveTowards(voiceLoop.volume, gm.State == GameState.Caught ? 0.5f : 0f, Time.unscaledDeltaTime);
                return;
            }
            if (!agent.isOnNavMesh)
            {
                Reattach();
                return;
            }

            float dt = Time.deltaTime;
            if (!gm.HuntersAwake)
            {
                if (State != HunterState.Dormant) GoDormant();
                agent.isStopped = true;
                UpdateRig();
                UpdateVoice(dt);
                return;
            }
            if (State == HunterState.Dormant) WakeUp();

            if (State == HunterState.Stunned)
            {
                agent.isStopped = true;
                stunTimer -= dt;
                if (stunTimer <= 0f) Recover();
                UpdateRig();
                return;
            }
            if (State == HunterState.Attack)
            {
                AttackUpdate(gm, dt);
                UpdateRig();
                return;
            }

            agent.isStopped = false;
            Sense(gm.Player, dt);

            switch (State)
            {
                case HunterState.Patrol: Patrol(dt); break;
                case HunterState.Suspicious: Suspicious(dt); break;
                case HunterState.Investigate: Investigate(dt); break;
                case HunterState.Chase: Chase(gm, dt); break;
                case HunterState.Search: Search(dt); break;
                case HunterState.CheckSpot: CheckSpot(dt); break;
            }

            OpenDoorsAhead(dt);
            UpdateRig();
            UpdateVoice(dt);
        }

        // ---------- senses ----------

        float SightRange(PlayerController p)
        {
            if (IsKeeper) return Tune.keeperSight;
            float range = Mathf.Lerp(Tune.wifeSightDark, Tune.wifeSightLit, Visibility.OfPlayer(p));
            return p.IsCrouching ? range * 0.8f : range;
        }

        float FlatAngle(Vector3 to)
        {
            Vector3 facing = transform.forward;
            facing.y = 0f;
            to.y = 0f;
            return to.sqrMagnitude < 0.0001f ? 0f : Vector3.Angle(facing, to);
        }

        bool LineOfSight(PlayerController p)
        {
            Vector3 from = EyePosition;
            return !Physics.Linecast(from, p.ChestPosition, Layers.SightMask, QueryTriggerInteraction.Ignore) ||
                   !Physics.Linecast(from, p.EyePosition, Layers.SightMask, QueryTriggerInteraction.Ignore);
        }

        void Sense(PlayerController p, float dt)
        {
            canSee = false;
            Vector3 playerPos = p.transform.position;
            if (!p.IsHidden)
            {
                Vector3 to = p.ChestPosition - EyePosition;
                float dist = to.magnitude;
                float range = SightRange(p);
                float angle = FlatAngle(to);
                bool touching = dist < 1.2f && Mathf.Abs(to.y) < 1.4f;
                if ((touching || (dist < range && angle < Fov * 0.5f)) && LineOfSight(p))
                {
                    canSee = true;
                    Vector3 vel = (playerPos - prevPlayerPos) / Mathf.Max(dt, 0.0001f);
                    vel.y = 0f;
                    lastSeen = Time.time;
                    lastSeenPos = playerPos;
                    lastSeenVel = Vector3.ClampMagnitude(vel, 4.5f);
                    if (State != HunterState.Chase)
                    {
                        float t = Mathf.Lerp(0.45f, 2.2f, Mathf.Clamp01(dist / range)) * Tune.detectTime;
                        if (p.IsCrouching) t *= 1.5f;
                        else if (p.IsSprinting) t *= 0.7f;
                        if (!p.IsMoving) t *= 1.25f;
                        if (!touching && angle > Fov * 0.3f) t *= 1.6f; // edge of vision
                        if (touching) t = Mathf.Min(t, 0.35f);
                        awareness = Mathf.Min(1f, awareness + dt / t);
                    }
                }
            }
            prevPlayerPos = playerPos;
            if (!canSee && State != HunterState.Chase) awareness = Mathf.Max(0f, awareness - dt * 0.22f);

            if (State == HunterState.Chase || (State == HunterState.CheckSpot && spotCertain)) return;
            if (awareness >= 1f) StartChase();
            else if (canSee && awareness >= SuspicionLevel && State != HunterState.Suspicious) BecomeSuspicious();
        }

        void OnNoise(Noise n)
        {
            if (State == HunterState.Dormant || State == HunterState.Stunned || State == HunterState.Attack) return;
            var gm = GameManager.I;
            if (gm == null || gm.State != GameState.Playing || !gm.HuntersAwake) return;

            Vector3 ear = EyePosition;
            float dist = Vector3.Distance(n.position, ear);
            float reach = n.radius * (n.alarm ? 1f : HearingMul);
            if (dist > reach) return;
            int walls = 0;
            float muffle = n.alarm ? 1f : NoiseSystem.Muffle(n.position, ear, out walls);
            reach *= muffle;
            if (dist > reach) return;

            float strength = 1f - dist / reach;
            float error = Mathf.Clamp(Tune.noiseError * dist * (1f + 0.6f * walls) * (1.4f - strength), 0.4f, n.alarm ? 8f : 5f);
            Vector2 r = Random.insideUnitCircle * error;
            Vector3 guess = n.position + new Vector3(r.x, 0f, r.y);
            lastHeard = Time.time;

            if (State == HunterState.Chase)
            {
                // Footsteps keep a chase alive, but only point roughly where the player went.
                if (!canSee) chaseTarget = n.position + new Vector3(r.x, 0f, r.y) * 0.5f;
                return;
            }
            if (State == HunterState.CheckSpot && spotCertain) return;
            // Already following a fresh lead: only a clearly louder sound changes the plan.
            if (IsSearching && Time.time - lastLead < 2.5f && strength < leadStrength * 1.3f) return;
            leadStrength = strength;
            lastLead = Time.time;
            StartInvestigate(guess, strength > 0.55f || n.alarm);
        }

        // The player climbed into a wardrobe or under a bed: a hunter finds them only if it watched.
        void OnPlayerHid(HidingSpot spot)
        {
            if (State == HunterState.Dormant || State == HunterState.Stunned || State == HunterState.Attack) return;
            var gm = GameManager.I;
            if (gm == null || gm.State != GameState.Playing) return;
            var p = gm.Player;
            bool attentive = State == HunterState.Chase || awareness >= 0.5f;
            if (!attentive) return;
            Vector3 to = p.ChestPosition - EyePosition;
            float dist = to.magnitude;
            float range = Mathf.Max(SightRange(p) * 1.2f, 3.5f);
            bool inView = dist < 1.5f || (dist < range && FlatAngle(to) < Fov * 0.6f);
            if (!inView || !LineOfSight(p)) return;

            spotTarget = spot;
            spotCertain = true;
            spotWillCatch = Random.value < Tune.sawHideCatch;
            checkedSpots.Clear();
            checkedSpots.Add(spot);
            spotsToCheck = 0;
            reactTimer = 0f;
            State = HunterState.CheckSpot;
            waitTimer = -1f;
            TrySetDestination(spot.exitPoint.position);
        }

        // ---------- states ----------

        void GoDormant()
        {
            State = HunterState.Dormant;
            awareness = 0f;
            if (agent.isOnNavMesh) agent.ResetPath();
        }

        void WakeUp()
        {
            State = HunterState.Patrol;
            waitTimer = Random.Range(0.5f, 2.5f);
        }

        void Patrol(float dt)
        {
            agent.speed = WalkSpeed;
            if (patrolPoints == null || patrolPoints.Length == 0) return;
            if (!agent.hasPath && !agent.pathPending)
            {
                waitTimer -= dt;
                if (waitTimer > 0f) return;
                for (int tries = 0; tries < 8; tries++)
                {
                    int i = Random.Range(0, patrolPoints.Length);
                    if (i == lastPatrol || i == prevPatrol || patrolPoints[i] == null) continue;
                    if (TrySetDestination(patrolPoints[i].position))
                    {
                        prevPatrol = lastPatrol;
                        lastPatrol = i;
                        break;
                    }
                }
                return;
            }
            if (Arrived(0.6f))
            {
                agent.ResetPath();
                waitTimer = Random.Range(2f, 5f);
            }
        }

        // Caught a glimpse: stop, stare, creep closer. Breaking line of sight now still saves the player.
        void BecomeSuspicious()
        {
            State = HunterState.Suspicious;
            stateTimer = 0f;
            if (agent.isOnNavMesh) agent.ResetPath();
            Sfx.PlayAt(idleKey, EyePosition, 0.6f, 2f, 14f, 0.08f, SfxBus.Voice);
        }

        void Suspicious(float dt)
        {
            stateTimer += dt;
            Face(lastSeenPos, dt);
            if (stateTimer > 0.9f)
            {
                agent.speed = WalkSpeed * 0.7f;
                repathTimer -= dt;
                if (repathTimer <= 0f)
                {
                    repathTimer = 0.5f;
                    TrySetDestination(lastSeenPos);
                }
            }
            if (!canSee && Time.time - lastSeen > 2.5f)
            {
                // Lost it: go and look where it was.
                leadStrength = 0.3f;
                lastLead = Time.time;
                StartInvestigate(lastSeenPos, false);
            }
        }

        void StartInvestigate(Vector3 position, bool hurry)
        {
            if (!TrySetDestination(position)) return;
            if (State == HunterState.Patrol) Sfx.PlayAt(idleKey, EyePosition, 0.7f, 2f, 16f, 0.08f, SfxBus.Voice);
            State = HunterState.Investigate;
            urgent = hurry;
            stateTimer = 0f;
            waitTimer = -1f;
        }

        void Investigate(float dt)
        {
            agent.speed = WalkSpeed * (urgent ? 1.6f : 1.25f);
            stateTimer += dt;
            if (waitTimer < 0f)
            {
                if (Arrived(0.9f) || stateTimer > 25f)
                {
                    agent.ResetPath();
                    waitTimer = Random.Range(2.5f, 4f);
                }
                return;
            }
            waitTimer -= dt;
            if (waitTimer <= 0f) BeginSpotChecks(Tune.spotChecks > 0 && Random.value < 0.5f ? 1 : 0, 4.5f);
        }

        void StartChase()
        {
            State = HunterState.Chase;
            awareness = 1f;
            stateTimer = 0f;
            repathTimer = 0f;
            reactTimer = Tune.reaction;
            chaseTarget = lastSeenPos;
            checkedSpots.Clear();
            if (agent.isOnNavMesh) agent.ResetPath();
            Sfx.PlayAt(alertKey, EyePosition, 1f, 3f, 28f, 0.05f, SfxBus.Voice);
            GameManager.I.OnChaseStarted(this);
        }

        void Chase(GameManager gm, float dt)
        {
            var player = gm.Player;
            if (reactTimer > 0f)
            {
                // The shout before the run: the player's head start.
                reactTimer -= dt;
                agent.isStopped = true;
                Face(player.transform.position, dt);
                return;
            }
            agent.isStopped = false;
            agent.speed = ChaseSpeed;

            float since = Time.time - lastSeen;
            if (canSee) chaseTarget = player.transform.position;
            else if (Time.time - lastHeard > 0.6f) chaseTarget = lastSeenPos + lastSeenVel * Mathf.Min(since, 1.2f);

            repathTimer -= dt;
            if (repathTimer <= 0f)
            {
                repathTimer = 0.25f;
                TrySetDestination(chaseTarget);
            }

            if (canSee)
            {
                Vector3 d = player.transform.position - transform.position;
                if (Mathf.Abs(d.y) < 1.2f && new Vector2(d.x, d.z).magnitude < CatchReach)
                {
                    BeginCatch(null);
                    return;
                }
            }

            float lose = Tune.loseSight;
            if (since > lose && Time.time - lastHeard > lose * 0.5f) BeginSearch();
        }

        void BeginSearch()
        {
            State = HunterState.Search;
            awareness = 0.6f;
            stateTimer = 0f;
            waitTimer = -1f;
            TrySetDestination(chaseTarget);
            GameManager.I.OnChaseEnded(this);
        }

        void Search(float dt)
        {
            // Still running for the first moments after losing the player, then a searching walk.
            agent.speed = stateTimer < 3f ? ChaseSpeed * 0.8f : WalkSpeed * 1.5f;
            stateTimer += dt;
            if (waitTimer < 0f)
            {
                if (Arrived(0.9f) || stateTimer > 14f)
                {
                    agent.ResetPath();
                    waitTimer = Random.Range(2.5f, 3.5f);
                }
                return;
            }
            waitTimer -= dt;
            if (waitTimer <= 0f) BeginSpotChecks(Tune.spotChecks, 6f);
        }

        void BeginSpotChecks(int count, float radius)
        {
            spotsToCheck = count;
            if (!NextSpot(radius)) ReturnToPatrol();
        }

        bool NextSpot(float radius)
        {
            while (spotsToCheck > 0)
            {
                HidingSpot best = null;
                float bestDist = radius;
                foreach (var spot in HidingSpot.All)
                {
                    if (spot == null || checkedSpots.Contains(spot)) continue;
                    if (Mathf.Abs(spot.exitPoint.position.y - transform.position.y) > 1.5f) continue;
                    float d = Vector3.Distance(spot.exitPoint.position, transform.position);
                    if (d < bestDist) { best = spot; bestDist = d; }
                }
                if (best == null) return false;
                spotsToCheck--;
                checkedSpots.Add(best);
                if (!TrySetDestination(best.exitPoint.position)) continue;
                spotTarget = best;
                spotCertain = false;
                spotWillCatch = false;
                State = HunterState.CheckSpot;
                waitTimer = -1f;
                return true;
            }
            return false;
        }

        void CheckSpot(float dt)
        {
            agent.speed = spotCertain ? ChaseSpeed : WalkSpeed * 1.3f;
            if (spotTarget == null) { ReturnToPatrol(); return; }
            if (waitTimer < 0f)
            {
                if (Arrived(1.0f))
                {
                    agent.ResetPath();
                    waitTimer = spotCertain ? 0.6f : Random.Range(1.2f, 2.2f);
                }
                return;
            }
            Face(spotTarget.transform.position, dt);
            waitTimer -= dt;
            if (waitTimer > 0f) return;

            bool found = spotTarget.Occupied && (spotCertain ? spotWillCatch : Random.value < Tune.searchCatch);
            if (found)
            {
                BeginCatch(spotTarget);
                return;
            }
            if (spotCertain)
            {
                // Sure of it, yet found nothing: stand there a while, then give up.
                spotCertain = false;
                awareness = 0.3f;
                if (GameManager.I != null) GameManager.I.OnChaseEnded(this);
            }
            if (!NextSpot(6f)) ReturnToPatrol();
        }

        void ReturnToPatrol()
        {
            if (IsHunting && GameManager.I != null) GameManager.I.OnChaseEnded(this);
            State = HunterState.Patrol;
            spotTarget = null;
            spotCertain = false;
            checkedSpots.Clear();
            waitTimer = Random.Range(1f, 2.5f);
            if (agent.isOnNavMesh) agent.ResetPath();
        }

        // Wind-up before the blow; a hiding place is opened first so the catch is seen, not felt through a door.
        void BeginCatch(HidingSpot fromSpot)
        {
            State = HunterState.Attack;
            catchSpot = fromSpot;
            catchSent = false;
            attackTimer = fromSpot != null ? 0.6f : 0.3f;
            if (agent.isOnNavMesh)
            {
                agent.ResetPath();
                agent.isStopped = true;
            }
            if (fromSpot != null) fromSpot.SetDoors(true);
            if (rig != null) rig.TriggerAttack();
            Sfx.PlayAt(alertKey, EyePosition, 0.9f, 2f, 20f, 0.05f, SfxBus.Voice);
        }

        void AttackUpdate(GameManager gm, float dt)
        {
            if (catchSent) return;
            var p = gm.Player;
            Face(p.transform.position, dt);
            attackTimer -= dt;
            if (attackTimer > 0f) return;
            Vector3 d = p.transform.position - transform.position;
            bool inReach = Mathf.Abs(d.y) < 1.3f && new Vector2(d.x, d.z).magnitude < 2.0f;
            bool stillInside = catchSpot != null && p.IsHidden && p.CurrentHiding == catchSpot;
            if (inReach || stillInside)
            {
                catchSent = true;
                gm.PlayerCaught(this);
                return;
            }
            // Dodged the swing.
            State = HunterState.Chase;
            reactTimer = 0f;
            repathTimer = 0f;
            awareness = 1f;
        }

        public void Stun()
        {
            if (State == HunterState.Stunned) return;
            bool wasHunting = IsHunting;
            State = HunterState.Stunned;
            stunTimer = GameSettings.StunSeconds;
            awareness = 0f;
            if (agent.isOnNavMesh) agent.ResetPath();
            Sfx.PlayAt("stunned", EyePosition, 1f, 3f, 26f, 0.05f, SfxBus.Voice);
            if (wasHunting) GameManager.I.OnChaseEnded(this);
        }

        void Recover()
        {
            State = HunterState.Patrol;
            waitTimer = 1.5f;
            lastSeen = -100f;
        }

        // Back to the starting post for a new night; asleep until the grace period ends.
        public void ResetToHome()
        {
            State = HunterState.Dormant;
            awareness = 0f;
            lastSeen = lastHeard = lastLead = -100f;
            spotTarget = catchSpot = null;
            spotCertain = spotWillCatch = catchSent = false;
            checkedSpots.Clear();
            if (homePoint != null && agent != null)
            {
                if (!agent.enabled) agent.enabled = true;
                agent.Warp(homePoint.position);
                transform.rotation = homePoint.rotation;
                if (agent.isOnNavMesh)
                {
                    agent.ResetPath();
                    agent.isStopped = true;
                }
            }
            if (rig != null) rig.Stunned = false;
        }

        // ---------- helpers ----------

        // An agent that lost (or never found) the navmesh is put back on the nearest point.
        void Reattach()
        {
            reattachTimer -= Time.deltaTime;
            if (reattachTimer > 0f) return;
            reattachTimer = 0.5f;
            if (!agent.enabled) agent.enabled = true;
            if (!agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out var hit, 4f, NavMesh.AllAreas))
                agent.Warp(hit.position);
        }

        bool TrySetDestination(Vector3 position)
        {
            if (!agent.isOnNavMesh) return false;
            if (!NavMesh.SamplePosition(position, out var hit, 3f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            if (!agent.CalculatePath(hit.position, path) || path.status == NavMeshPathStatus.PathInvalid) return false;
            agent.SetPath(path);
            return true;
        }

        bool Arrived(float tolerance) =>
            !agent.pathPending && (!agent.hasPath || agent.remainingDistance <= Mathf.Max(tolerance, agent.stoppingDistance));

        void Face(Vector3 point, float dt)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return;
            transform.rotation = Ease.Damp(transform.rotation, Quaternion.LookRotation(to), 6f, dt);
        }

        void OpenDoorsAhead(float dt)
        {
            doorTimer -= dt;
            if (doorTimer > 0f) return;
            doorTimer = 0.15f;
            Vector3 move = agent.desiredVelocity;
            move.y = 0f;
            if (move.sqrMagnitude < 0.01f) return;
            move.Normalize();
            foreach (var door in Door.All)
            {
                if (door.IsOpen || door.locked || door.Blockers > 0 || !door.aiCanOpen) continue;
                Vector3 to = door.Center - transform.position;
                if (Mathf.Abs(to.y) > 1.6f) continue;
                to.y = 0f;
                float d = to.magnitude;
                if (d > 1.5f) continue;
                if (d > 0.5f && Vector3.Dot(to / d, move) < 0.25f) continue;
                door.Open(transform.position, false);
            }
        }

        void UpdateRig()
        {
            if (rig == null) return;
            rig.Speed = agent.isOnNavMesh ? agent.velocity.magnitude : 0f;
            rig.Stunned = State == HunterState.Stunned;
            rig.Alert = IsHunting ? 1f : State == HunterState.Suspicious ? 0.5f : 0f;
            var gm = GameManager.I;
            bool look = gm != null && gm.Player != null && (IsHunting || (canSee && awareness > 0.25f));
            rig.lookTarget = look ? gm.Player.head : null;
            rig.lookWeight = look ? 1f : 0f;
            rig.lookAround = (waitTimer > 0f && (State == HunterState.Investigate || State == HunterState.Search)) || State == HunterState.Dormant;
        }

        void UpdateVoice(float dt)
        {
            if (voiceLoop != null)
            {
                float want = State == HunterState.Dormant ? 0.25f : State == HunterState.Chase ? (IsKeeper ? 0.9f : 0.15f) : 0.55f;
                voiceLoop.volume = Mathf.MoveTowards(voiceLoop.volume, want, dt * 0.6f);
            }
            if (State == HunterState.Patrol)
            {
                idleVoiceTimer -= dt;
                if (idleVoiceTimer <= 0f)
                {
                    idleVoiceTimer = Random.Range(18f, 42f);
                    Sfx.PlayAt(idleKey, EyePosition, 0.7f, 2f, 18f, 0.08f, SfxBus.Voice);
                }
            }
        }

        void Footstep()
        {
            float vol = stepVolume * (State == HunterState.Chase ? 1f : 0.75f);
            Sfx.PlayAt(stepKey, transform.position, vol, 2f, stepRange, 0.08f);
        }

        // ---------- test hooks ----------

        public bool CertainOfSpot => State == HunterState.CheckSpot && spotCertain;
        public Vector3 Destination => agent != null && agent.isOnNavMesh && agent.hasPath ? agent.destination : transform.position;

        // Puts the hunter straight into a chase with a fresh sighting, for automated checks.
        public void DebugStartChase(Vector3 seenAt, bool react = false)
        {
            lastSeen = Time.time;
            lastSeenPos = seenAt;
            lastSeenVel = Vector3.zero;
            StartChase();
            if (!react) reactTimer = 0f;
        }

        // Awake, calm and standing still at a given spot, for automated checks.
        public void DebugHold(Vector3 position, float yaw)
        {
            if (!agent.enabled) agent.enabled = true;
            agent.Warp(position);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (agent.isOnNavMesh) agent.ResetPath();
            State = HunterState.Patrol;
            awareness = 0f;
            canSee = false;
            spotTarget = catchSpot = null;
            spotCertain = spotWillCatch = catchSent = false;
            checkedSpots.Clear();
            lastSeen = lastHeard = lastLead = -100f;
            prevPlayerPos = GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.transform.position : position;
            waitTimer = 999f;
        }
    }
}
