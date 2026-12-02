using UnityEngine;

namespace AlpineRush
{
    [RequireComponent(typeof(Rigidbody))]
    [DefaultExecutionOrder(100)]
    public class ArcadeVehicle : MonoBehaviour
    {
        public bool IsPlayer;
        public float MaxSpeed = 64f;
        public float NitroSpeed = 82f;
        public float Acceleration = 30f;
        public float Brake = 46f;
        public float ReverseSpeed = 14f;

        public float Throttle;
        public float Steer;
        public bool Drift;
        public bool Nitro;

        public float ForwardSpeed { get; private set; }
        public float NitroAmount { get; private set; } = 1f;
        public bool NitroActive { get; private set; }
        public bool IsDrifting { get; private set; }
        public bool OnRoad { get; private set; }
        public bool Grounded { get; private set; }
        public float SpeedKmh => Mathf.Abs(ForwardSpeed) * 3.6f;
        public float Speed01 => Mathf.Clamp01(Mathf.Abs(ForwardSpeed) / MaxSpeed);

        // Editor hold-test drives the car without keyboard input.
        public bool Scripted;
        public float ScriptedThrottle = 1f;
        public int RecoveryCount { get; private set; }
        public string LastRecovery = "";
        public float RailDistance;
        public float BoostKick { get; private set; }

        Rigidbody body;
        Racer racer;
        float yaw;
        float lateral;
        float verticalSpeed;
        float airborneTime;
        float stuckTime;
        float progressStillTime;
        float progressMark = -1f;
        float respawnLock;
        float impactLock;
        float jumpLock;
        const float RideHeight = 0.16f;

        void Awake()
        {
            EnsureReady();
        }

        public void EnsureReady()
        {
            if (body == null) body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            if (racer == null) racer = GetComponent<Racer>();
            // Chassis queries must not hit this collider, or the ground probe
            // locks onto the roof and the car never finds the road.
            gameObject.layer = AlpineLayers.Vehicle;

            var box = GetComponent<BoxCollider>();
            if (box == null) box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.78f, 0f);
            box.size = new Vector3(1.62f, 0.72f, 3.55f);
        }

        public void Place(Vector3 position, float yawDegrees, float speed)
        {
            Place(position, Quaternion.Euler(0f, yawDegrees, 0f), speed);
        }

        public void Place(Vector3 position, Quaternion rotation, float speed)
        {
            EnsureReady();
            yaw = rotation.eulerAngles.y;
            ForwardSpeed = speed;
            lateral = 0f;
            verticalSpeed = 0f;
            airborneTime = 0f;
            stuckTime = 0f;
            progressStillTime = 0f;
            progressMark = -1f;
            respawnLock = 0.6f;
            CommitPose(position, rotation);
        }

        public void RefillNitro()
        {
            NitroAmount = 1f;
        }

        public void ApplyBoost(float speed)
        {
            ForwardSpeed = Mathf.Max(ForwardSpeed, speed);
            NitroAmount = 1f;
            BoostKick = 1f;
        }

        void FixedUpdate()
        {
            Step(Time.fixedDeltaTime);
        }

        public void Step(float dt)
        {
            EnsureReady();
            if (racer == null) racer = GetComponent<Racer>();
            respawnLock = Mathf.Max(0f, respawnLock - dt);
            jumpLock = Mathf.Max(0f, jumpLock - dt);
            BoostKick = Mathf.MoveTowards(BoostKick, 0f, dt * 1.35f);

            var race = RaceManager.Instance;
            bool racing = Scripted || (race != null && race.Phase == RacePhase.Racing && (racer == null || !racer.Finished));
            if (Scripted)
            {
                Throttle = ScriptedThrottle;
                Steer = 0f;
                Drift = false;
                Nitro = false;
            }
            else if (IsPlayer && racing)
            {
                DrivingInput.Poll();
                Throttle = DrivingInput.Throttle;
                Steer = DrivingInput.Steer;
                Drift = DrivingInput.Drift;
                Nitro = DrivingInput.Nitro;
            }

            if (!racing)
            {
                Throttle = ForwardSpeed > 2f ? -0.7f : 0f;
                Steer = 0f;
                Drift = false;
                Nitro = false;
            }

            Vector3 pos = body.position;
            bool grounded = Probe(pos, out RaycastHit ground);
            Grounded = grounded;
            OnRoad = grounded && ground.collider != null && ground.collider.gameObject.layer == AlpineLayers.Road;

            float speedCap = MaxSpeed;
            float accel = Acceleration;
            NitroActive = false;
            if (Nitro && Throttle > 0.2f && NitroAmount > 0.02f && grounded && OnRoad)
            {
                NitroActive = true;
                NitroAmount = Mathf.Max(0f, NitroAmount - dt * 0.34f);
                speedCap = NitroSpeed;
                accel *= 1.55f;
            }
            else
            {
                NitroAmount = Mathf.Min(1f, NitroAmount + dt * (Throttle > 0.2f ? 0.045f : 0.14f));
            }

            if (!OnRoad && grounded) speedCap = Mathf.Min(speedCap, 15f);

            if (grounded && Throttle > 0.05f)
                ForwardSpeed = Mathf.MoveTowards(ForwardSpeed, speedCap, accel * Throttle * dt);
            else if (Throttle < -0.05f)
            {
                if (ForwardSpeed > 0.4f) ForwardSpeed = Mathf.MoveTowards(ForwardSpeed, 0f, Brake * dt);
                else ForwardSpeed = Mathf.MoveTowards(ForwardSpeed, -ReverseSpeed, Acceleration * 0.65f * dt);
            }
            else ForwardSpeed = Mathf.MoveTowards(ForwardSpeed, 0f, 5.5f * dt);

            float speed01 = Mathf.Clamp01(Mathf.Abs(ForwardSpeed) / MaxSpeed);
            float steerRate = Mathf.Lerp(168f, 58f, speed01);
            if (Drift) steerRate *= 1.35f;
            float steerSign = ForwardSpeed < -1f ? -1f : 1f;
            yaw += Steer * steerRate * steerSign * dt;

            if (grounded && !Drift && Mathf.Abs(Steer) > 0.72f && Mathf.Abs(ForwardSpeed) > 36f)
                ForwardSpeed = Mathf.MoveTowards(ForwardSpeed, Mathf.Sign(ForwardSpeed) * 36f, 7f * Mathf.Abs(Steer) * dt);

            IsDrifting = Drift && grounded && Mathf.Abs(ForwardSpeed) > 10f;
            float grip = IsDrifting ? 4.5f : 28f;
            if (IsDrifting)
            {
                float kick = Steer * ForwardSpeed * 0.55f;
                lateral = Mathf.MoveTowards(lateral, kick, 28f * dt);
                ForwardSpeed *= 1f - 0.22f * dt;
            }
            lateral = Mathf.MoveTowards(lateral, 0f, grip * dt * (6f + Mathf.Abs(ForwardSpeed) * 0.12f));

            Vector3 flatForward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            if (grounded && ground.normal.y < 0.8f && race != null && race.Track != null && racer != null)
            {
                var stickSample = race.Track.SampleAtDistance(racer.TrackDistance);
                Vector3 trackFwd = Vector3.ProjectOnPlane(stickSample.Tangent, ground.normal);
                if (trackFwd.sqrMagnitude > 0.001f)
                {
                    float stick = Mathf.InverseLerp(0.8f, 0.2f, ground.normal.y);
                    flatForward = Vector3.Slerp(flatForward, trackFwd.normalized, stick).normalized;
                    if (flatForward.sqrMagnitude > 0.001f)
                        yaw = Mathf.Atan2(flatForward.x, flatForward.z) * Mathf.Rad2Deg;
                }
            }
            Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward);
            Vector3 move = (flatForward * ForwardSpeed + flatRight * lateral) * dt;
            Vector3 wallNormal = Vector3.zero;
            float hitSpeed = 0f;
            pos = Slide(pos, Quaternion.Euler(0f, yaw, 0f), ref move, ref wallNormal, ref hitSpeed);
            if (wallNormal.sqrMagnitude > 0.01f)
            {
                Vector3 vel = flatForward * ForwardSpeed + flatRight * lateral;
                vel = Vector3.ProjectOnPlane(vel, wallNormal.normalized);
                ForwardSpeed = Vector3.Dot(vel, flatForward);
                lateral = Vector3.Dot(vel, flatRight);
                if (hitSpeed > 7f && impactLock <= 0f)
                {
                    impactLock = 0.35f;
                    var audio = GetComponent<VehicleAudio>();
                    if (audio != null) audio.PlayImpact(Mathf.Clamp01(hitSpeed / 18f));
                }
            }
            impactLock = Mathf.Max(0f, impactLock - dt);

            bool wasGrounded = Grounded;
            float slopeCarry = 0f;
            if (race != null && race.Track != null && racer != null)
                slopeCarry = Vector3.Dot(race.Track.SampleAtDistance(racer.TrackDistance).Tangent, Vector3.up);
            grounded = Probe(pos, out ground);
            bool magnet = false;
            if (!grounded && race != null && race.Track != null && racer != null)
            {
                var magnetSample = race.Track.SampleAtDistance(racer.TrackDistance);
                Vector3 magnetNormal = magnetSample.Normal.sqrMagnitude > 0.2f ? magnetSample.Normal.normalized : Vector3.up;
                Vector3 rel = pos - magnetSample.Position;
                float side = Mathf.Abs(Vector3.Dot(rel, magnetSample.Right));
                float ahead = Mathf.Abs(Vector3.Dot(rel, magnetSample.Tangent));
                float above = Vector3.Dot(rel, magnetNormal);
                if (side < race.Track.HalfWidth + 2f && ahead < 12f && above < 10f && above > -8f)
                {
                    grounded = true;
                    magnet = true;
                    ground.point = magnetSample.Position;
                    ground.normal = magnetNormal;
                }
            }
            Grounded = grounded;
            OnRoad = magnet || (grounded && ground.collider != null && ground.collider.gameObject.layer == AlpineLayers.Road);
            float launch = 0f;
            if (race != null && race.Track != null && racer != null)
                launch = race.Track.SampleAtDistance(racer.TrackDistance).Launch;
            if (grounded && jumpLock <= 0f && launch > 0.5f && ForwardSpeed > 26f)
            {
                verticalSpeed = Mathf.Max(verticalSpeed, ForwardSpeed * 0.36f + 4f);
                grounded = false;
                Grounded = false;
                OnRoad = false;
                airborneTime = 0.02f;
                jumpLock = 0.62f;
            }
            Quaternion rotation;
            if (grounded && jumpLock <= 0f)
            {
                float gap = Vector3.Dot(pos - ground.point, ground.normal);
                bool road = OnRoad || (ground.collider != null && ground.collider.gameObject.layer == AlpineLayers.Road);
                float glue = RideHeight + (road ? 8f : 1.15f);
                float sink = road ? -8f : -0.5f;
                if (gap < glue && gap > sink)
                {
                    pos += ground.normal * (RideHeight - gap);
                    if (ground.normal.y < 0.72f)
                    {
                        Vector3 off = Vector3.ProjectOnPlane(pos - ground.point, ground.normal);
                        pos -= off * Mathf.Clamp01(12f * dt);
                    }
                    airborneTime = 0f;
                    verticalSpeed = 0f;
                    Vector3 fwd = Vector3.ProjectOnPlane(flatForward, ground.normal).normalized;
                    if (fwd.sqrMagnitude < 0.001f) fwd = flatForward;
                    rotation = Quaternion.LookRotation(fwd, ground.normal);
                }
                else
                {
                    grounded = false;
                    Grounded = false;
                    rotation = Quaternion.Euler(0f, yaw, 0f);
                }
            }
            else rotation = Quaternion.Euler(0f, yaw, 0f);

            if (!grounded && wasGrounded)
                verticalSpeed = Mathf.Max(verticalSpeed, ForwardSpeed * slopeCarry);

            if (!grounded)
            {
                airborneTime += dt;
                verticalSpeed += Physics.gravity.y * dt;
                pos += Vector3.up * verticalSpeed * dt;
            }

            if (OnRoad && race != null && race.Track != null && racer != null && ForwardSpeed > 0.5f
                && race.Track.SampleAtDistance(racer.TrackDistance).Normal.y < 0.55f)
            {
                float next = racer.TrackDistance + ForwardSpeed * dt;
                var rail = race.Track.SampleAtDistance(next);
                Vector3 railNormal = rail.Normal.sqrMagnitude > 0.2f ? rail.Normal.normalized : ground.normal;
                Vector3 railForward = rail.Tangent.sqrMagnitude > 0.2f ? rail.Tangent.normalized : flatForward;
                pos = rail.Position + railNormal * RideHeight;
                yaw = Mathf.Atan2(railForward.x, railForward.z) * Mathf.Rad2Deg;
                rotation = Quaternion.LookRotation(railForward, railNormal);
                racer.TrackDistance = next;
                RailDistance = next;
            }

            CommitPose(pos, rotation);

            bool canRecover = respawnLock <= 0f && racer != null && race != null && race.Track != null
                && race.Phase != RacePhase.Finished;
            if (canRecover)
            {
                var sample = race.Track.SampleAtDistance(racer.TrackDistance);
                Vector3 up = sample.Normal.sqrMagnitude > 0.01f ? sample.Normal : Vector3.up;
                float above = Vector3.Dot(pos - sample.Position, up);
                float side = Mathf.Abs(Vector3.Dot(pos - sample.Position, sample.Right));
                bool offRoad = side > race.Track.HalfWidth + 6f;
                bool falling = pos.y < -12f || (offRoad && above < -4f) || (!Grounded && airborneTime > 2.4f && offRoad);
                bool stuck = racing && Mathf.Abs(Throttle) > 0.5f && Mathf.Abs(ForwardSpeed) < 1.4f;
                stuckTime = stuck ? stuckTime + dt : 0f;

                if (racer != null && race.Track != null)
                {
                    float along = racer.TrackDistance;
                    if (progressMark < 0f) progressMark = along;
                    float advanced = Mathf.Repeat(along - progressMark, race.Track.Length);
                    if (advanced > race.Track.Length * 0.5f) advanced -= race.Track.Length;
                    if (advanced > 3f)
                    {
                        progressMark = along;
                        progressStillTime = 0f;
                    }
                    else if (Mathf.Abs(Throttle) > 0.2f)
                    {
                        progressStillTime += dt;
                    }
                }

                bool stuckRespawn = racing && stuckTime > 2.3f;
                bool progressRespawn = racing && progressStillTime > 4.5f;
                if (falling || stuckRespawn || progressRespawn)
                {
                    LastRecovery = falling ? "fall" : stuckRespawn ? "stuck" : "progress";
                    Respawn();
                }
            }
        }

        void CommitPose(Vector3 pos, Quaternion rotation)
        {
            body.position = pos;
            body.rotation = rotation;
            transform.SetPositionAndRotation(pos, rotation);
        }

        bool Probe(Vector3 pos, out RaycastHit hit)
        {
            hit = default;
            var track = RaceManager.Instance != null ? RaceManager.Instance.Track : null;
            if (track != null && racer != null)
            {
                var sample = track.SampleAtDistance(racer.TrackDistance);
                Vector3 normal = sample.Normal.sqrMagnitude > 0.25f ? sample.Normal.normalized : Vector3.up;
                float lat = Vector3.Dot(pos - sample.Position, sample.Right);
                float limit = track.HalfWidth + track.Shoulder + 1.5f;
                lat = Mathf.Clamp(lat, -limit, limit);
                Vector3 origin = sample.Position + sample.Right * lat + normal * 12f;
                if (Physics.Raycast(origin, -normal, out hit, 36f, 1 << AlpineLayers.Road, QueryTriggerInteraction.Ignore)
                    && Vector3.Dot(hit.normal, normal) > 0.2f)
                    return true;
            }

            // Long world-down cast reacquires terrain even after the car has dropped
            // well below the short probe that used to start at the chassis.
            var hits = Physics.RaycastAll(pos + Vector3.up * 30f, Vector3.down, 120f, AlpineLayers.GroundMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider != null && hits[i].collider.transform.root == transform) continue;
                bool road = hits[i].collider != null && hits[i].collider.gameObject.layer == AlpineLayers.Road;
                if (!road && hits[i].normal.y < 0.45f) continue;
                if (road && Vector3.Dot(hits[i].normal, Vector3.up) < -0.2f) continue;
                if (hits[i].distance < best)
                {
                    best = hits[i].distance;
                    hit = hits[i];
                    found = true;
                }
            }
            return found;
        }

        Vector3 Slide(Vector3 pos, Quaternion rotation, ref Vector3 move, ref Vector3 wallNormal, ref float hitSpeed)
        {
            Vector3 half = new Vector3(0.78f, 0.32f, 1.65f);
            for (int pass = 0; pass < 2; pass++)
            {
                float mag = move.magnitude;
                if (mag < 0.0005f) break;
                Vector3 dir = move / mag;
                Vector3 center = pos + rotation * new Vector3(0f, 0.8f, 0f);
                bool hitWall = Physics.BoxCast(center, half, dir, out RaycastHit hit, rotation, mag + 0.08f, AlpineLayers.WallMask, QueryTriggerInteraction.Ignore)
                    && hit.normal.y < 0.5f;
                if (!hitWall && Physics.BoxCast(center, half, dir, out RaycastHit carHit, rotation, mag + 0.08f, 1 << AlpineLayers.Vehicle, QueryTriggerInteraction.Ignore)
                    && carHit.collider.transform.root != transform && carHit.normal.y < 0.5f)
                {
                    hit = carHit;
                    hitWall = true;
                }
                if (hitWall)
                {
                    float travel = Mathf.Max(0f, hit.distance - 0.07f);
                    pos += dir * Mathf.Min(travel, mag);
                    wallNormal += hit.normal;
                    hitSpeed = Mathf.Max(hitSpeed, mag / Time.fixedDeltaTime);
                    move = Vector3.ProjectOnPlane(move, hit.normal);
                    if (hit.distance < 0.04f) pos += hit.normal * 0.06f;
                }
                else
                {
                    pos += move;
                    move = Vector3.zero;
                    break;
                }
            }
            return pos;
        }

        public void Respawn()
        {
            var race = RaceManager.Instance;
            if (race == null || racer == null || race.Track == null) return;
            int index = Mathf.Clamp(racer.CheckpointIndex, 0, race.Track.CheckpointDistances.Length - 1);
            float distance = race.Track.CheckpointDistances[index] + 8f;
            TrackSupport.PoseOnRoad(race.Track, distance, 0f, out Vector3 pos, out Quaternion rotation);
            Place(pos, rotation, 8f);
            racer.TrackDistance = distance;
            RecoveryCount++;
        }
    }

    public static class TrackSupport
    {
        public const float Clearance = 0.7f;

        public static void PoseOnRoad(TrackData track, float distance, float lateral, out Vector3 position, out Quaternion rotation)
        {
            var sample = track.SampleAtDistance(distance);
            Vector3 normal = sample.Normal.sqrMagnitude > 0.25f ? sample.Normal.normalized : Vector3.up;
            Vector3 tangent = sample.Tangent.sqrMagnitude > 0.25f ? sample.Tangent : Vector3.forward;
            tangent = Vector3.ProjectOnPlane(tangent, normal);
            if (tangent.sqrMagnitude < 0.0001f) tangent = Vector3.ProjectOnPlane(Vector3.forward, normal);
            if (tangent.sqrMagnitude < 0.0001f) tangent = Vector3.forward;
            rotation = Quaternion.LookRotation(tangent.normalized, normal);
            position = sample.Position + sample.Right * lateral + normal * Clearance;

            Vector3 origin = sample.Position + sample.Right * lateral + normal * 12f;
            if (Physics.Raycast(origin, -normal, out RaycastHit hit, 36f, 1 << AlpineLayers.Road, QueryTriggerInteraction.Ignore)
                && Vector3.Dot(hit.normal, normal) > 0.2f)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(tangent, hit.normal);
                if (fwd.sqrMagnitude < 0.0001f) fwd = tangent;
                rotation = Quaternion.LookRotation(fwd.normalized, hit.normal);
                position = hit.point + hit.normal * Clearance;
            }
        }
    }
}
