using XClient.UI.ViewModels;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Markdig;
using System.Windows.Media;

namespace XClient.UI.Elements.Controls
{
    [ContentProperty("MarkdownText")]
    [Localizability(LocalizationCategory.Text)]
    class MarkdownTextBlock : TextBlock
    {
        private static readonly MarkdownPipeline _markdownPipeline = new MarkdownPipelineBuilder()
                .UseEmphasisExtras(Markdig.Extensions.EmphasisExtras.EmphasisExtraOptions.Marked)
                .UseSoftlineBreakAsHardlineBreak()
                .Build();

        private static readonly System.Windows.Media.FontFamily _codeFont = new("Consolas");

        public static readonly DependencyProperty MarkdownTextProperty = 
            DependencyProperty.Register(nameof(MarkdownText), typeof(string), typeof(MarkdownTextBlock),
                new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnTextMarkdownChanged));

        [Localizability(LocalizationCategory.Text)]
        public string MarkdownText
        {
            get => (string)GetValue(MarkdownTextProperty);
            set => SetValue(MarkdownTextProperty, value);
        }

        private static System.Windows.Documents.Inline? GetWpfInlineFromMarkdownInline(Markdig.Syntax.Inlines.Inline inline) => inline switch
        {
            LiteralInline literal => new Run(literal.ToString()),
            LineBreakInline => new LineBreak(),
            CodeInline code => new Run(code.Content) { FontFamily = _codeFont },
            HtmlEntityInline entity => new Run(entity.Transcoded.ToString()),
            HtmlInline html => new Run(html.Tag),
            AutolinkInline link => new Hyperlink(new Run(link.Url))
            {
                Command = GlobalViewModel.OpenWebpageCommand,
                CommandParameter = link.IsEmail ? $"mailto:{link.Url}" : link.Url
            },
            LinkInline { Url: { Length: > 0 } url } link => AddChildren(new Hyperlink
            {
                Command = GlobalViewModel.OpenWebpageCommand,
                CommandParameter = url
            }, link),
            EmphasisInline { DelimiterChar: '=' } highlight => AddChildren(new Span { Background = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)) }, highlight),
            EmphasisInline { DelimiterCount: 1 } italic => AddChildren(new Italic(), italic),
            EmphasisInline bold => AddChildren(new Bold(), bold),
            ContainerInline container => AddChildren(new Span(), container),
            _ => null
        };

        private static Span AddChildren(Span span, ContainerInline container)
        {
            AddInlines(span.Inlines, container);
            return span;
        }

        private static void AddInlines(InlineCollection target, ContainerInline container)
        {
            foreach (var inline in container)
            {
                var wpfInline = GetWpfInlineFromMarkdownInline(inline);

                if (wpfInline is not null)
                    target.Add(wpfInline);
            }
        }

        private static void AddBlocks(InlineCollection target, ContainerBlock blocks, int lineBreaks)
        {
            bool first = true;

            foreach (var block in blocks)
            {
                if (block is LinkReferenceDefinitionGroup)
                    continue;

                for (int i = 0; i < lineBreaks && !first; i++)
                    target.Add(new LineBreak());

                first = false;

                switch (block)
                {
                    case LeafBlock { Inline: not null } paragraph:
                        AddInlines(target, paragraph.Inline);
                        break;

                    case LeafBlock code:
                        target.Add(new Run(code.Lines.ToString()));
                        break;

                    case ListItemBlock item:
                        target.Add(new Run(item.Parent is ListBlock { IsOrdered: true } ? $"{item.Order}. " : "• "));
                        AddBlocks(target, item, 1);
                        break;

                    case ContainerBlock container:
                        AddBlocks(target, container, 1);
                        break;
                }
            }
        }

        private static void OnTextMarkdownChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs dependencyPropertyChangedEventArgs)
        {
            if (dependencyObject is not MarkdownTextBlock markdownTextBlock)
                return;

            if (dependencyPropertyChangedEventArgs.NewValue is not string rawDocument)
                return;

            markdownTextBlock.Inlines.Clear();
            AddBlocks(markdownTextBlock.Inlines, Markdown.Parse(rawDocument, _markdownPipeline), 2);
        }
    }
}
