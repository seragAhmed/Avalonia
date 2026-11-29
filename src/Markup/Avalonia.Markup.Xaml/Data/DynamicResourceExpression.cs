using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Core;
using Avalonia.Logging;
using Avalonia.Markup.Xaml.Converters;
using Avalonia.Media;
using Avalonia.Styling;

namespace Avalonia.Markup.Xaml.MarkupExtensions
{
    internal class DynamicResourceExpression : UntypedBindingExpressionBase
    {
        private static readonly ConditionalWeakTable<IResourceHost, SharedHostSubscription> s_sharedHosts = new();
        private static readonly ConditionalWeakTable<IResourceProvider, SharedProviderSubscription> s_sharedProviders = new();

        private readonly object _resourceKey;
        private readonly object? _anchor;
        private IResourceHost? _host;
        private IResourceProvider? _provider;
        private bool _overrideThemeVariant;
        private bool _targetTypeIsBrush;
        private ThemeVariant? _themeVariant;
        private bool _isSharedHost;
        private LinkedListNode<DynamicResourceExpression>? _sharedHostNode;
        private LinkedListNode<DynamicResourceExpression>? _sharedProviderNode;

        public DynamicResourceExpression(
            object resourceKey,
            object? anchor,
            ThemeVariant? themeVariant,
            BindingPriority priority)
            : base(priority)
        {
            _resourceKey = resourceKey;
            _anchor = anchor;
            _themeVariant = themeVariant;
        }

        internal object ResourceKey => _resourceKey;

        public override string Description => $"DynamicResource {_resourceKey}";

        protected override void StartCore()
        {
            if (!TryGetResourceHost(out _host))
            {
                // The target is not an IResourceHost, so we need to find one from the anchor.
                if (_anchor is IResourceProvider provider)
                {
                    _provider = provider;
                    _host = provider.Owner;
                    _overrideThemeVariant = _themeVariant is not null;
                }
            }

            // If we wouldn't find a host or provider then log an error: we can't do anything.
            if (_host is null && _provider is null)
            {
                Log("Unable to find IResourceHost or IResourceProvider from which to lookup " +
                    $"DynamicResource {_resourceKey}.", LogEventLevel.Error);
                return;
            }

            // Hook up events.
            if (_provider is not null)
                _sharedProviderNode = s_sharedProviders.GetValue(_provider, p => new(p)).AddLast(this);

            // A host other than the target (such as the application) can be used by many expressions.
            _isSharedHost = !TryGetTarget(out var target) || !ReferenceEquals(target, _host);
            Subscribe(_host);

            // And publish the initial value.
            _targetTypeIsBrush = TargetType == typeof(IBrush);
            PublishValue();
        }

        protected override void StopCore()
        {
            if (_sharedProviderNode is not null)
            {
                _sharedProviderNode.List!.Remove(_sharedProviderNode);
                _sharedProviderNode = null;
            }

            Unsubscribe(_host);
            _host = null;
            _provider = null;
        }

        private void OnResourceProviderOwnerChanged(object? sender, EventArgs e)
        {
            Unsubscribe(_host);
            _host = _provider?.Owner;
            Subscribe(_host);
            PublishValue();
        }

        private void ResourcesChanged(object? sender, ResourcesChangedEventArgs e) => PublishValue();

        private void ActualThemeVariantChanged(object? sender, EventArgs e)
        {
            if (!IsRunning)
                return;

            _themeVariant = ((IThemeVariantHost)sender!).ActualThemeVariant;
            PublishValue();
        }

        private void PublishValue()
        {
            if (_host is not null)
            {
                var theme = _themeVariant;
                var value = _host.FindResource(theme, _resourceKey) ?? AvaloniaProperty.UnsetValue;
                var convertedValue = _targetTypeIsBrush ?
                    ColorToBrushConverter.Convert(value, typeof(IBrush)) :
                    value;
                PublishValue(convertedValue);
            }
            else
            {
                PublishValue(AvaloniaProperty.UnsetValue);
            }
        }

        private bool TryGetResourceHost([NotNullWhen(true)] out IResourceHost? host)
        {
            if (TryGetTarget(out var target) && target is IResourceHost targetHost)
            {
                host = targetHost;
                return true;
            }

            if (_anchor is IResourceHost anchorHost)
            {
                host = anchorHost;
                return host is not null;
            }

            host = null;
            return false;
        }

        private void Subscribe(IResourceHost? host)
        {
            if (host is not null)
            {
                if (_isSharedHost)
                    _sharedHostNode = s_sharedHosts.GetValue(host, h => new(h)).AddLast(this);
                else
                    host.ResourcesChanged += ResourcesChanged;

                if (!_overrideThemeVariant && _host is IThemeVariantHost themeVariantHost)
                {
                    _themeVariant = themeVariantHost.ActualThemeVariant;

                    if (!_isSharedHost)
                        themeVariantHost.ActualThemeVariantChanged += ActualThemeVariantChanged;
                }
            }
        }

        private void Unsubscribe(IResourceHost? host)
        {
            if (_sharedHostNode is not null)
            {
                _sharedHostNode.List!.Remove(_sharedHostNode);
                _sharedHostNode = null;
            }
            else if (host is not null)
            {
                host.ResourcesChanged -= ResourcesChanged;

                if (!_overrideThemeVariant && _host is IThemeVariantHost themeVariantHost)
                    themeVariantHost.ActualThemeVariantChanged -= ActualThemeVariantChanged;
            }
        }

        // Expressions using a shared host or provider subscribe through a single handler, because removing
        // one of thousands of handlers from a multicast delegate is O(n) (#23004).
        private sealed class SharedHostSubscription : LinkedList<DynamicResourceExpression>
        {
            public SharedHostSubscription(IResourceHost host)
            {
                host.ResourcesChanged += OnResourcesChanged;

                if (host is IThemeVariantHost themeVariantHost)
                    themeVariantHost.ActualThemeVariantChanged += OnActualThemeVariantChanged;
            }

            private void OnResourcesChanged(object? sender, ResourcesChangedEventArgs e)
            {
                foreach (var expression in this.ToArray())
                    expression.ResourcesChanged(sender, e);
            }

            private void OnActualThemeVariantChanged(object? sender, EventArgs e)
            {
                foreach (var expression in this.ToArray())
                {
                    if (!expression._overrideThemeVariant)
                        expression.ActualThemeVariantChanged(sender, e);
                }
            }
        }

        private sealed class SharedProviderSubscription : LinkedList<DynamicResourceExpression>
        {
            public SharedProviderSubscription(IResourceProvider provider)
                => provider.OwnerChanged += OnOwnerChanged;

            private void OnOwnerChanged(object? sender, EventArgs e)
            {
                foreach (var expression in this.ToArray())
                    expression.OnResourceProviderOwnerChanged(sender, e);
            }
        }
    }
}
