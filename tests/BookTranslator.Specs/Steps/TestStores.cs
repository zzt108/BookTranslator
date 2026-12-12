using BookTranslator.Core.Platform;
using BookTranslator.Core.Projects;

namespace BookTranslator.Specs.Steps;

public static class TestStores
{
    /// <summary>The project store over the scenario's <c>projects</c> folder.</summary>
    public static FileProjectStore Projects(TempFolder temp, IFolderRecycler? recycler = null,
                                            TimeProvider? clock = null) =>
        new(() => temp.File("projects"), recycler ?? new RecordingFolderRecycler(temp.File("bin")), clock);
}
