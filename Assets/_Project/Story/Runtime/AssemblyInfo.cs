using System.Runtime.CompilerServices;

// Test assemblies of this area may access internals (ARCHITECTURE.md §8).
[assembly: InternalsVisibleTo("HollowBelow.Story.Tests")]
[assembly: InternalsVisibleTo("HollowBelow.Story.EditModeTests")]
[assembly: InternalsVisibleTo("HollowBelow.Story.PlayModeTests")]

// The content set builder (editor only) writes the serialized content through internal setters.
[assembly: InternalsVisibleTo("HollowBelow.Story.Editor")]
