using oomtm450PuckMod_Ruleset.UI.RefUI.Game;
using System;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Panels {
    /// <summary>Lifecycle every panel shares, so RefUIManager can treat them uniformly (Composite).</summary>
    public interface IRefPanel : IDisposable {
        /// <summary>Called each time the UI is shown: reset transient state, refresh data.</summary>
        void OnShow();

        /// <summary>Called when the user clicks empty space: close any open popup.</summary>
        void OnClickOutside();

        /// <summary>Called every frame while the UI is shown.</summary>
        void OnUpdate();
    }

    /// <summary>
    /// Base class for panels (Template Method): gives access to the root and command sender,
    /// and owns the panel's game-event subscriptions so they are always released on Dispose.
    /// </summary>
    public abstract class RefPanel : IRefPanel {
        private readonly DisposableBag _subscriptions = new DisposableBag();

        protected VisualElement Root { get; }
        protected ICommandSender Commands { get; }

        protected RefPanel(VisualElement root, ICommandSender commands) {
            Root = root;
            Commands = commands;
        }

        public virtual void OnShow() { }

        public virtual void OnClickOutside() { }

        public virtual void OnUpdate() { }

        public void Dispose() {
            _subscriptions.Dispose();
            OnDispose();
        }

        /// <summary>Override for extra cleanup; subscriptions are already released.</summary>
        protected virtual void OnDispose() { }

        /// <summary>Subscribes to a typed event of the game until the panel is disposed.</summary>
        protected void Subscribe<T>(Action<T> handler) {
            _subscriptions.Add(new EventSubscription<T>(handler));
        }

        protected void Send(string command) => Commands.Send(command);
    }
}
