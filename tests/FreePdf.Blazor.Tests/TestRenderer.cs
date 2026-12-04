using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

// BL0006: the render-tree types are public for renderers like this one, but Microsoft may change them between
// major versions. Only this test helper uses them; the FreePdf.Blazor package does not.
#pragma warning disable BL0006

namespace FreePdf.Blazor.Tests
{
    /// <summary>
    /// A small renderer for component tests, built on ASP.NET Core's own <see cref="Renderer"/>.
    /// It renders a root component, turns its render tree into a <see cref="TestElement"/> tree after every render,
    /// and dispatches clicks. Every Task it returns completes when the component has finished all its async work.
    /// </summary>
    public sealed class TestRenderer<TComponent> : Renderer where TComponent : IComponent
    {
        private readonly List<Exception> _errors = new List<Exception>();
        private int _componentId;

        private TestRenderer(IServiceProvider services) : base(services, NullLoggerFactory.Instance)
        {
        }

        /// <inheritdoc />
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        /// <summary>The component under test.</summary>
        public TComponent Instance { get; private set; } = default!;

        /// <summary>The markup as of the latest render.</summary>
        public TestElement Root { get; private set; } = new TestElement("#root");

        /// <summary>The markup after every render, oldest first.</summary>
        public List<TestElement> History { get; } = new List<TestElement>();

        /// <summary>Renders <typeparamref name="TComponent"/> with the given parameters and waits until it is idle.</summary>
        public static async Task<TestRenderer<TComponent>> RenderAsync(Action<IServiceCollection> configureServices, IDictionary<string, object?>? parameters = null)
        {
            var services = new ServiceCollection();
            configureServices(services);
            var renderer = new TestRenderer<TComponent>(services.BuildServiceProvider());

            await renderer.Dispatcher.InvokeAsync(() =>
            {
                renderer.Instance = (TComponent)renderer.InstantiateComponent(typeof(TComponent));
                renderer._componentId = renderer.AssignRootComponentId(renderer.Instance);
                return renderer.RenderRootComponentAsync(renderer._componentId, ParameterView.FromDictionary(parameters ?? new Dictionary<string, object?>()));
            });
            renderer.ThrowIfFailed();
            return renderer;
        }

        /// <summary>Sets parameters on the component, as a parent re-rendering would, and waits until it is idle.</summary>
        public async Task SetParametersAsync(IDictionary<string, object?> parameters)
        {
            await Dispatcher.InvokeAsync(() => Instance.SetParametersAsync(ParameterView.FromDictionary(parameters)));
            ThrowIfFailed();
        }

        /// <summary>Clicks the element's <c>onclick</c> handler and waits until the component is idle.</summary>
        public async Task ClickAsync(TestElement element)
        {
            if (!element.EventHandlers.TryGetValue("onclick", out var handlerId))
            {
                throw new InvalidOperationException($"<{element.Name} class=\"{element.Attribute("class")}\"> has no onclick handler.");
            }

            await Dispatcher.InvokeAsync(() => DispatchEventAsync(handlerId, null, new MouseEventArgs()));
            ThrowIfFailed();
        }

        /// <inheritdoc />
        protected override void HandleException(Exception exception) => _errors.Add(exception);

        /// <inheritdoc />
        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch)
        {
            var root = new TestElement("#root");
            var frames = GetCurrentRenderTreeFrames(_componentId);
            Build(frames.Array, 0, frames.Count, root);
            Root = root;
            History.Add(root);
            return Task.CompletedTask;
        }

        private void ThrowIfFailed()
        {
            if (_errors.Count > 0)
            {
                throw new AggregateException("The component threw while rendering.", _errors);
            }
        }

        /// <summary>Turns frames [start, end) into children of <paramref name="parent"/>.</summary>
        private static void Build(RenderTreeFrame[] frames, int start, int end, TestElement parent)
        {
            for (var i = start; i < end; i++)
            {
                var frame = frames[i];
                switch (frame.FrameType)
                {
                    case RenderTreeFrameType.Element:
                    {
                        var element = new TestElement(frame.ElementName);
                        var subtreeEnd = i + frame.ElementSubtreeLength;
                        var child = i + 1;
                        for (; child < subtreeEnd && frames[child].FrameType == RenderTreeFrameType.Attribute; child++)
                        {
                            var attribute = frames[child];
                            if (attribute.AttributeEventHandlerId != 0)
                            {
                                element.EventHandlers[attribute.AttributeName] = attribute.AttributeEventHandlerId;
                            }
                            else if (attribute.AttributeValue is bool flag)
                            {
                                if (flag) element.Attributes[attribute.AttributeName] = "";
                            }
                            else
                            {
                                element.Attributes[attribute.AttributeName] = Convert.ToString(attribute.AttributeValue, System.Globalization.CultureInfo.InvariantCulture) ?? "";
                            }
                        }

                        Build(frames, child, subtreeEnd, element);
                        parent.Children.Add(element);
                        i = subtreeEnd - 1;
                        break;
                    }

                    case RenderTreeFrameType.Region:
                        Build(frames, i + 1, i + frame.RegionSubtreeLength, parent);
                        i += frame.RegionSubtreeLength - 1;
                        break;

                    case RenderTreeFrameType.Text:
                        parent.Children.Add(TestElement.TextNode(frame.TextContent));
                        break;

                    case RenderTreeFrameType.Markup:
                        parent.Children.Add(TestElement.TextNode(frame.MarkupContent));
                        break;
                }
            }
        }
    }

    /// <summary>An element (or text node) from a rendered component.</summary>
    public sealed class TestElement
    {
        private readonly string? _text;

        public TestElement(string name) => Name = name;

        private TestElement(string name, string text) : this(name) => _text = text;

        public string Name { get; }

        public Dictionary<string, string> Attributes { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, ulong> EventHandlers { get; } = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);

        public List<TestElement> Children { get; } = new List<TestElement>();

        /// <summary>The text of this element and everything inside it.</summary>
        public string TextContent
        {
            get
            {
                if (_text != null) return _text;
                var sb = new StringBuilder();
                foreach (var child in Children) sb.Append(child.TextContent);
                return sb.ToString();
            }
        }

        internal static TestElement TextNode(string text) => new TestElement("#text", text);

        public string? Attribute(string name) => Attributes.TryGetValue(name, out var value) ? value : null;

        public bool HasAttribute(string name) => Attributes.ContainsKey(name);

        public bool HasClass(string cssClass) =>
            (Attribute("class") ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Contains(cssClass);

        /// <summary>All descendants with this tag name (or any tag, for null) and, optionally, this CSS class.</summary>
        public List<TestElement> FindAll(string? tag, string? cssClass = null)
        {
            var found = new List<TestElement>();
            Collect(this, tag, cssClass, found);
            return found;
        }

        /// <summary>The only descendant matching <see cref="FindAll"/>; fails if there is not exactly one.</summary>
        public TestElement Find(string? tag, string? cssClass = null)
        {
            var found = FindAll(tag, cssClass);
            if (found.Count != 1)
            {
                throw new InvalidOperationException($"Expected one <{tag ?? "*"}> with class \"{cssClass}\", found {found.Count}.");
            }

            return found[0];
        }

        private static void Collect(TestElement element, string? tag, string? cssClass, List<TestElement> found)
        {
            foreach (var child in element.Children)
            {
                if (child._text != null) continue;
                if ((tag == null || child.Name == tag) && (cssClass == null || child.HasClass(cssClass)))
                {
                    found.Add(child);
                }

                Collect(child, tag, cssClass, found);
            }
        }
    }
}
