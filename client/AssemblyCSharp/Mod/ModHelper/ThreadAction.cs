using System;
using System.Threading;

namespace Mod.ModHelper
{
    public abstract class ThreadAction<T> where T : ThreadAction<T>, new()
    {
        public static T gI { get; } = new T();

        public bool IsActing => _running && threadAction != null && threadAction.IsAlive;

        private readonly object _sync = new object();
        protected Thread threadAction;
        protected volatile bool _running;

        protected abstract void action();

        public void performAction()
        {
            if (IsActing) return;
            executeAction();
        }

        public void toggle(bool? isActing = null)
        {
            lock (_sync)
            {
                if (isActing == null) isActing = !IsActing;
                if (isActing.Value)
                {
                    if (!IsActing) executeAction();
                }
                else
                {
                    _running = false;
                }
            }
        }

        protected void executeAction()
        {
            lock (_sync)
            {
                _running = true;
                threadAction = new Thread(action) { IsBackground = true };
                threadAction.Start();
            }
        }
    }

    public abstract class ThreadActionUpdate<T> : ThreadAction<T> where T : ThreadActionUpdate<T>, new()
    {
        public abstract int Interval { get; }

        protected override void action()
        {
            Thread self = Thread.CurrentThread;
            while (_running && threadAction == self)
            {
                try { update(); }
                catch { }
                Thread.Sleep(Interval);
            }
        }

        protected abstract void update();
    }
}
