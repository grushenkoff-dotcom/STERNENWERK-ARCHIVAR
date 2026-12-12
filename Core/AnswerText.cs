using Markdig;
namespace Archivar;
public static class AnswerText {
    static readonly MarkdownPipeline Pipeline=new MarkdownPipelineBuilder().UsePipeTables().DisableHtml().Build();
    public static string Plain(string markdown)=>Markdig.Markdown.ToPlainText(markdown,Pipeline);
    public static string Export(string markdown,string extension)=>extension.Equals(".md",StringComparison.OrdinalIgnoreCase)?markdown:Plain(markdown);
}
