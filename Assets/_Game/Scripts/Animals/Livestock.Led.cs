using UnityEngine;
using UnityEngine.AI;

namespace Game.Animals
{
    /// <summary>
    /// A farm animal led home (hunt 10's goats): it walks after someone out of its area, and then goes into its pen by
    /// itself. Owner, 2026-12-23: led home, they went in a straight line, through the pen's rails. It has no agent (few
    /// of them ever leave their area): it asks the navigation mesh for the way now and then and walks it itself, never
    /// off the mesh, which keeps half a metre from anything solid, and where there is room its whole length from it (it
    /// swung its head through a fence as it turned beside one). The pen's gap is too narrow for the mesh, so from the
    /// ground before it, it goes from point to point, one animal at a time.
    /// </summary>
    public sealed partial class Livestock
    {
        // the one it walks after, and how far behind; going into its pen: the points of the way in (the first over the
        // mesh), whose turn it is, and the hunter, whom it goes round
        Transform leader, hunter;
        float leadGap, pace, hurryUntil, heldSince;
        bool homing;
        Vector3[] wayIn;
        int wayAt, turn;
        static int turns;

        // the way over the navigation mesh, worked out afresh now and then
        NavMeshPath path;
        Vector3[] corners;
        int cornerCount, corner;
        Vector3 pathTo;
        float pathUntil;
        bool onMesh;

        /// <summary>It is walking after someone (<see cref="Follow"/>).</summary>
        public bool Following => leader;
        /// <summary>It is on its way into its pen (<see cref="WalkInto"/>), not there yet.</summary>
        public bool Homing => homing;

        /// <summary>Walks after <paramref name="who"/> wherever it goes, round fences and trees, keeping about
        /// <paramref name="gap"/> metres behind, out of its area (hunt 10: a lost goat led home). A startle sends it off
        /// a few metres, then it comes on.</summary>
        public void Follow(Transform who, float gap)
        {
            leader = who; leadGap = gap; homing = false;
            pathUntil = 0f; onMesh = false;
        }

        /// <summary>Goes into a new area from wherever it is (a goat led back to its pen), and stays there: round to the
        /// first point of the way in, through the others one after another, and on to a clear spot inside.
        /// <paramref name="mind"/>: someone about whom it does not walk into (the hunter).</summary>
        public void WalkInto(Vector3 centre, Vector2 half, float yaw, Vector3[] way, Transform mind)
        {
            leader = null; hunter = mind;
            SetArea(centre, half, yaw);
            homing = true; wayIn = way; wayAt = 0; turn = ++turns;
            hurryUntil = pathUntil = heldSince = 0f; onMesh = false;
            Vector3 from = way.Length > 0 ? way[way.Length - 1] : transform.position;
            target = FarSpot(from, from, false);
        }

        /// <summary>Another is coming in at this point: if it stands near it, it walks over to the far side.</summary>
        public void MakeRoom(Vector3 at)
        {
            if (leader || homing || mode == Mode.Run) return;
            var (tail, nose) = Stand();
            var p = new Vector2(at.x, at.z);
            if (Between(tail, nose, p, p) > 1.2f) return;
            WalkTo(FarSpot(at, transform.position, true));
        }

        // a clear spot in its area, well away from where the others come in; it goes there from `me` (`turning`: it stands
        // there now, turned its own way)
        Vector3 FarSpot(Vector3 from, Vector3 me, bool turning)
        {
            Vector3 spot = turning ? me : areaCentre; float most = float.MinValue;
            for (int i = 0; i < 40; i++)
            {
                Vector3 p = InArea(me, Flat(RandomPointInArea() - me)), way = Flat(p - me);
                if (way.magnitude < Least) continue;
                way.Normalize();
                float room = turning ? WayRoom(p) : InSolid(p, way) ? -1f : Gap(Line(me, p, way), Enough);
                if (room <= -1f) continue;
                float score = room * 4f + Mathf.Min(2.5f, Flat(p - from).magnitude) * 0.5f;
                if (score > most) { most = score; spot = p; }
            }
            return spot;
        }

        // after its leader: stands while close enough, walks when it falls behind, trots when it is well behind (the
        // distance is by the way it has to go)
        void FollowStep(float dt)
        {
            Vector3 way = Toward(leader.position, out float far);
            if (far < leadGap || (mode != Mode.Walk && far < leadGap + 1.2f)) { Halt(); return; }
            // it keeps up: the further behind, the quicker (a walking hunter, 2.8 m/s, has it trotting some 4 m back)
            Go(OffEdges(Round(way)), Mathf.Clamp((far - leadGap) * 1.25f + 0.5f, 0.6f, followRunSpeed), dt, true);
        }

        // into its pen: at a trot to the ground before the gap, at a walk through it, then to its spot
        void HomeStep(float dt)
        {
            Vector3 way; float far;
            while (true)
            {
                Vector3 goal = wayAt < wayIn.Length ? wayIn[wayAt] : target;
                if (wayAt == 0 && wayIn.Length > 0) way = Toward(goal, out far);
                else
                {
                    way = Flat(goal - transform.position); far = way.magnitude;
                    way = far > 0.01f ? way / far : transform.forward;
                }
                float near = wayAt == 0 ? 0.35f : wayAt < wayIn.Length ? 0.2f : 0.25f;
                // (the hunter standing on the first point: near him will do)
                if (wayAt == 0 && hunter && Flat(hunter.position - goal).magnitude < 1.1f) near = 1.2f;
                // (one it has gone past: on to the next, it does not turn back for it)
                bool past = wayAt > 0 && wayAt < wayIn.Length && Vector3.Dot(way, Flat(goal - wayIn[wayAt - 1])) < 0f;
                if (far > near && !past) break;
                if (wayAt >= wayIn.Length) { homing = false; Idle(Random.Range(idleSeconds.x, idleSeconds.y)); return; }
                wayAt++;
            }
            bool outside = wayAt == 0, hurry = Time.time < hurryUntil;
            float speed = outside ? (hurry ? runSpeed * 1.1f : homeSpeed) : hurry ? homeSpeed : openingSpeed;
            // one after another: a step behind the one ahead of it, and in the gap behind anyone at all. It waits for the
            // hunter to move out of the gap; past an animal that stays there it goes on after a while
            float free = FreeAhead(way, outside, out bool forHunter);
            if (free < 0.7f || (mode == Mode.Idle && free < 1.2f))
            {
                if (heldSince <= 0f) heldSince = Time.time;
                if (forHunter || Time.time - heldSince < 6f) { Halt(); return; }
                speed = openingSpeed;
            }
            else
            {
                heldSince = 0f;
                speed = Mathf.Min(speed, 0.3f + (free - 0.7f) * 1.6f);
            }
            if (outside) { way = Round(way); if (Flat(wayIn[0] - transform.position).magnitude > 1.5f) way = OffEdges(way); }
            Go(way, speed, dt, outside);
        }

        // a step along a way at a pace, turning as it goes: forward only once roughly facing it, no sliding sideways
        void Go(Vector3 way, float speed, float dt, bool overMesh)
        {
            mode = Mode.Walk;
            pace = Mathf.MoveTowards(pace, speed, (speed > pace ? 5f : 8f) * dt);
            bool trot = pace > followTrotFrom * (currentState == runState ? 0.85f : 1f);
            Play(trot ? runState : walkState);
            SetClipSpeed(Mathf.Clamp(pace / (trot ? runClipSpeed : walkClipSpeed), 0.7f, 1.5f));
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way, Vector3.up), turnDegreesPerSecond * 2.5f * dt);
            float facing = Mathf.Clamp01(Vector3.Dot(transform.forward, way));
            Vector3 next = transform.position + transform.forward * pace * facing * facing * dt;
            transform.position = Ground(overMesh ? KeepToMesh(next) : next);
        }

        // stands for now, on its way
        void Halt()
        {
            pace = 0f;
            if (mode != Mode.Idle)
            {
                mode = Mode.Idle;
                nextIdleClip = 0f;
                SetClipSpeed(1f);
                Play(idleStates.Length > 0 ? idleStates[0] : walkState);
            }
            IdleClips();
        }

        // how far ahead of its nose the next one on its way is (m, 3 at most): before the gap, one whose turn is before
        // its own; in the gap, anyone
        float FreeAhead(Vector3 way, bool outside, out bool forHunter)
        {
            Vector2 along = new Vector2(way.x, way.z), nose = Line(transform.position, transform.position, way).nose;
            float free = 3f; bool man = false;
            void Meet(Vector2 at, float wide, bool isHunter)
            {
                Vector2 to = at - nose;
                float ahead = Vector2.Dot(to, along);
                if (Mathf.Abs(to.x * along.y - to.y * along.x) > wide || ahead < -0.6f || ahead >= free) return;
                free = Mathf.Max(0f, ahead); man = isHunter;
            }
            foreach (var o in all)
            {
                if (o == this || (outside && !(o.homing && o.turn < turn))) continue;
                var (tail, head) = o.Line(o.transform.position, o.transform.position, o.transform.forward);
                for (int i = 0; i <= 2; i++) Meet(Vector2.Lerp(tail, head, i * 0.5f), Wide + o.Wide + 0.05f, false);
            }
            if (!outside && hunter) Meet(new Vector2(hunter.position.x, hunter.position.z), Wide + 0.4f, true);
            forHunter = man;
            return free;
        }

        // round another animal standing in its way, or the hunter, not through them
        Vector3 Round(Vector3 way)
        {
            float bend = 0f;
            void Past(Vector2 near, float room)
            {
                Vector3 to = new Vector3(near.x, 0f, near.y) - Flat(transform.position);
                float d = to.magnitude;
                if (d > room || d < 0.01f || Vector3.Dot(way, to) < -0.2f * d) return;
                float b = (1f - d / room) * 75f;
                bend += Vector3.Cross(way, to).y >= 0f ? -b : b;   // (it is on the right: to the left)
            }
            Vector2 me = new Vector2(transform.position.x, transform.position.z);
            foreach (var o in all)
            {
                if (o == this || o.transform == leader) continue;
                var (tail, nose) = o.Line(o.transform.position, o.transform.position, o.transform.forward);
                Vector2 line = nose - tail;
                Past(tail + line * Mathf.Clamp01(Vector2.Dot(me - tail, line) / Mathf.Max(1e-6f, line.sqrMagnitude)), 1.4f);
            }
            if (homing && hunter) Past(new Vector2(hunter.position.x, hunter.position.z), 1.4f);
            return Quaternion.AngleAxis(Mathf.Clamp(bend, -80f, 80f), Vector3.up) * way;
        }

        // ---------- the navigation mesh ----------

        // which way to go to get somewhere round fences and trees, and how far it is that way. Where it cannot be
        // reached, to the nearest ground that can; where there is no mesh at all, straight
        Vector3 Toward(Vector3 goal, out float far)
        {
            Vector3 me = transform.position;
            if (Time.time >= pathUntil || Flat(goal - pathTo).sqrMagnitude > 0.25f)
            {
                pathUntil = Time.time + 0.4f; pathTo = goal;
                path ??= new NavMeshPath();
                corners ??= new Vector3[48];
                corner = cornerCount = 0;
                if (NavMesh.SamplePosition(me, out var from, 2f, NavMesh.AllAreas) && NavMesh.SamplePosition(goal, out var to, 4f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path))
                    cornerCount = path.GetCornersNonAlloc(corners);
            }
            Vector3 way = Flat(goal - me);
            far = way.magnitude;
            if (cornerCount > 0)
            {
                // on to the next corner a little before each, so that it rounds it (it goes round wide: OffEdges)
                float reach = Mathf.Clamp(0.15f + pace * 0.12f, 0.25f, 0.6f) + (corner > 0 ? Room * 0.8f : 0f);
                while (corner < cornerCount - 1 && Flat(corners[corner] - me).magnitude < reach) corner++;
                way = Flat(corners[corner] - me);
                far = way.magnitude;
                if (corner == cornerCount - 1 && far < 0.3f) { far = 0f; return transform.forward; }   // as near as it can get
                for (int i = corner + 1; i < cornerCount; i++) far += Flat(corners[i] - corners[i - 1]).magnitude;
                far += Flat(goal - corners[cornerCount - 1]).magnitude;   // (it has gone on since, or stands off the mesh)
            }
            return way.sqrMagnitude > 1e-4f ? way.normalized : transform.forward;
        }

        // how far inside the mesh's edge (half a metre from fences and trees) its middle must be for its nose to clear them
        // whichever way it turns
        float Room => Mathf.Max(0f, body.x * transform.lossyScale.z - 0.4f);

        // a way bent off the mesh's edge where it runs close along it
        Vector3 OffEdges(Vector3 way)
        {
            Vector3 me = transform.position;
            if (Room <= 0f || !NavMesh.SamplePosition(me, out var at, 1f, NavMesh.AllAreas) ||
                !NavMesh.FindClosestEdge(at.position, out var edge, NavMesh.AllAreas) || edge.distance >= Room) return way;
            Vector3 off = Flat(at.position - edge.position);
            off = off.sqrMagnitude > 1e-4f ? off.normalized : Flat(edge.normal).normalized;
            Vector3 bent = way + off * ((1f - edge.distance / Room) * 1.2f);
            return bent.sqrMagnitude > 0.01f ? bent.normalized : way;
        }

        // a step kept on the mesh: at its edge it slides along it (one that starts off it may walk onto it)
        Vector3 KeepToMesh(Vector3 next)
        {
            bool was = onMesh;
            onMesh = NavMesh.SamplePosition(next, out var hit, 1f, NavMesh.AllAreas);
            if (!onMesh) return next;
            Vector3 off = Flat(hit.position - next);
            if (off.sqrMagnitude < 0.0004f) return next;
            onMesh = was;
            return was ? new Vector3(hit.position.x, next.y, hit.position.z) : next;
        }

        // as far that way as the open ground goes, its nose short of what ends it
        Vector3 OverMesh(Vector3 from, Vector3 run)
        {
            if (!NavMesh.SamplePosition(from, out var at, 1f, NavMesh.AllAreas)) return from + run;
            if (!NavMesh.Raycast(at.position, at.position + run, out var edge, NavMesh.AllAreas)) return from + run;
            return from + Flat(run).normalized * Mathf.Max(0f, edge.distance - Mathf.Max(0.2f, Room));
        }
    }
}
