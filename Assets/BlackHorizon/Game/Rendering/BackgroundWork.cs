using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>Computes things on other threads and hands the results back to the main thread.</summary>
    internal sealed class BackgroundWork<TOrder, TResult>
    {
        // Leaves cores for the main thread, the render thread and the sound mixer.
        private static readonly int Workers = Math.Max(1, Math.Min(3, SystemInfo.processorCount - 3));

        private readonly ConcurrentQueue<TResult> _done = new ConcurrentQueue<TResult>();
        private readonly Func<TOrder, TResult> _compute;
        private int _running;

        /// <param name="compute">Runs on other threads, several at a time. Must not touch anything of Unity's.</param>
        public BackgroundWork(Func<TOrder, TResult> compute)
        {
            _compute = compute;
        }

        public bool HasRoom => Volatile.Read(ref _running) < Workers;

        public void Start(TOrder order)
        {
            Interlocked.Increment(ref _running);
            Task.Run(() =>
            {
                try
                {
                    _done.Enqueue(_compute(order));
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
                finally
                {
                    Interlocked.Decrement(ref _running);
                }
            });
        }

        public bool TryCollect(out TResult result) => _done.TryDequeue(out result);
    }
}
