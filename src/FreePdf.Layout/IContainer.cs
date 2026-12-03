namespace FreePdf.Layout
{
    /// <summary>
    /// A place in the document that holds one element. Fill it with the extension methods in
    /// <see cref="ContainerExtensions"/>: decorators such as <c>Padding</c> or <c>Background</c>
    /// return a new container for what goes inside them; content such as <c>Text</c>,
    /// <c>Column</c> or <c>Table</c> fills it.
    /// </summary>
    public interface IContainer
    {
    }

    /// <summary>A reusable piece of a document, such as an address block or a totals table.</summary>
    public interface IComponent
    {
        /// <summary>Fills the container.</summary>
        void Compose(IContainer container);
    }
}
