using System;
using System.Collections.Generic;

namespace oomtm450PuckMod_Ruleset.UI.RefUI {
    /// <summary>
    /// Subscription to one of the game's typed <see cref="EventManager"/> events, released with <see cref="Dispose"/>.
    /// Wrapping Subscribe/Unsubscribe in an IDisposable makes it impossible to forget the matching unsubscribe.
    /// </summary>
    /// <typeparam name="T">Type of the event of the game.</typeparam>
    public sealed class EventSubscription<T> : IDisposable {
        private Action<T> _handler;

        internal EventSubscription(Action<T> handler) {
            _handler = handler;
            EventManager.Subscribe<T>(handler);
        }

        public void Dispose() {
            if (_handler == null)
                return;

            EventManager.Unsubscribe<T>(_handler);
            _handler = null;
        }
    }

    /// <summary>Collects disposables so an owner can release all of them at once.</summary>
    public sealed class DisposableBag : IDisposable {
        private readonly List<IDisposable> _items = new List<IDisposable>();

        public T Add<T>(T item) where T : IDisposable {
            _items.Add(item);
            return item;
        }

        public void Dispose() {
            // Reverse order: release in the opposite order of acquisition.
            for (int i = _items.Count - 1; i >= 0; i--) {
                try {
                    _items[i]?.Dispose();
                }
                catch (Exception ex) {
                    RefUILog.LogError($"Error while disposing {_items[i]?.GetType().Name}.\n{ex}");
                }
            }
            _items.Clear();
        }
    }
}
