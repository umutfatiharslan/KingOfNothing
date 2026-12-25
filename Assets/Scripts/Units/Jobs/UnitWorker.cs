using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.Units
{
    /// <summary>State of a job after a tick.</summary>
    public enum JobState
    {
        Running,
        Done,
        Failed,
    }

    /// <summary>
    /// Something a character does on its own over time: walk to a tree and chop it, carry an object somewhere...
    /// </summary>
    public abstract class UnitJob
    {
        public abstract string Label { get; }

        /// <summary>Set by CharacterBrain: the job belongs to the daily routine (the player did not order it).</summary>
        public bool IsRoutine { get; set; }

        /// <summary>What the job works on (other characters look for something else).</summary>
        public virtual object TargetObject => null;

        /// <summary>Short text for the character list ("Chop Tree 2").</summary>
        public virtual string Activity => Label;

        /// <summary>Called once when the job becomes the current one.</summary>
        public virtual void Begin(Unit unit) { }

        /// <summary>
        /// True if the job works with the loot in the character's hands (stocking it). Any other job makes the
        /// character put its loot down first.
        /// </summary>
        public virtual bool KeepsLoot => false;

        /// <summary>True if the job goes on after the character went into a building (putting on gear).</summary>
        public virtual bool GoesOnInside => false;

        /// <summary>Called every frame while it is the current job.</summary>
        public abstract JobState Tick(Unit unit, float deltaTime);

        /// <summary>The job is dropped before it finished (new command, the unit is gone...). Clean up here.</summary>
        public virtual void Cancel(Unit unit) { }
    }

    /// <summary>
    /// Runs the jobs of one character one after another (added automatically by Unit). A move order from the
    /// player clears the queue.
    /// </summary>
    [DisallowMultipleComponent]
    public class UnitWorker : MonoBehaviour
    {
        [Tooltip("Log job start / end in the console.")]
        [SerializeField] bool logJobs;

        readonly Queue<UnitJob> queue = new Queue<UnitJob>();

        /// <summary>(job, state) when a job ends by itself (not when it is cancelled).</summary>
        public event System.Action<UnitJob, JobState> Finished;
        UnitJob current;
        Unit unit;

        public UnitJob Current => current;
        /// <summary>The running job, or the one just given that starts next frame (counts of who works on what).</summary>
        public UnitJob CurrentOrNext => current ?? (queue.Count > 0 ? queue.Peek() : null);
        public int QueuedCount => queue.Count + (current != null ? 1 : 0);
        public bool IsBusy => current != null || queue.Count > 0;

        void Awake() => unit = GetComponent<Unit>();

        /// <summary>Units that do not hear the player's orders now (inside Deafness's area).</summary>
        public static event System.Func<Unit, bool> CannotHear;

        /// <summary>Does the unit hear an order of the player now?</summary>
        public static bool Hears(Unit u)
        {
            if (CannotHear == null || u == null) return true;
            foreach (System.Func<Unit, bool> f in CannotHear.GetInvocationList())
                if (f(u)) return false;
            return true;
        }

        /// <summary>Adds a job; without append every other job is cancelled first.</summary>
        public void Assign(UnitJob job, bool append = false)
        {
            if (job == null) return;
            // Deafness: an order of the player is not heard
            if (!job.IsRoutine && !Hears(unit))
            {
                if (unit != null && unit.Villager != null) unit.Villager.Say(KingOfNothing.Visuals.PH.SymQuestion, 1f, true);
                return;
            }
            // An order of the player: the character's routine steps back
            if (!job.IsRoutine && unit != null && unit.Villager != null && unit.Villager.Brain != null) unit.Villager.Brain.OnPlayerOrder(false);
            if (!append)
            {
                ClearJobs();
                // A new order interrupts the walk of the previous one at once
                if (unit != null) unit.Stop();
            }
            queue.Enqueue(job);
        }

        /// <summary>Ends the running job early; the next queued job starts.</summary>
        public void EndCurrent()
        {
            if (current == null) return;
            current.Cancel(unit);
            current = null;
        }

        /// <summary>Forgets the orders that wait; the running job goes on.</summary>
        public void ClearQueue() => queue.Clear();

        public void ClearJobs()
        {
            if (current != null)
            {
                current.Cancel(unit);
                current = null;
            }
            queue.Clear();
        }

        void Update()
        {
            if (unit == null || unit.IsStunned) return;
            if (current == null)
            {
                if (queue.Count == 0) return;
                current = queue.Dequeue();
                if (logJobs) Debug.Log($"[{name}] starts: {current.Label}", this);
                if (!current.KeepsLoot && unit.Carrier != null && unit.Carrier.IsHolding) unit.Carrier.DropHere();
                current.Begin(unit);
            }

            var job = current;
            var state = job.Tick(unit, Time.deltaTime);
            if (state == JobState.Running) return;
            if (logJobs) Debug.Log($"[{name}] {(state == JobState.Done ? "finished" : "gave up")}: {job.Label}", this);
            // The job may have cleared the queue itself (entering a building)
            if (current == job) current = null;
            Finished?.Invoke(job, state);
        }

        void OnDisable() => ClearJobs();
    }
}
