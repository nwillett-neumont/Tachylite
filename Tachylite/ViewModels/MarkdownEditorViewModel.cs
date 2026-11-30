using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using Aspose.Pdf.Operators;
using CommunityToolkit.Mvvm.ComponentModel;
using Tachylite.Core.Models;
using Tachylite.Core.Services;
using Tachylite.Tests.Core.Services;

namespace Tachylite.ViewModels;

public abstract partial class MarkdownEditorViewModel : ViewModelBase, IDisposable
{
    protected readonly IFileSystemService _fileSystemService;
    protected readonly IValidationService _validationService;
    protected readonly IMarkdownService _markdownService;
    protected readonly IUndoService _undoService;

    [ObservableProperty]
    public partial string EditorText { get; set; } = "";

    [ObservableProperty]
    public partial string SwitchButtonText { get; set; } = "Preview";

    [ObservableProperty]
    public partial string MarkdownHtml { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewIsVisible))]
    public partial bool EditorIsVisible { get; set; } = true;

    public bool PreviewIsVisible => !EditorIsVisible;

    public MarkdownEditorViewModel(IFileSystemService fileSystemService, IValidationService validationService, IMarkdownService markdownService, IUndoService undoService)
    {
        _fileSystemService = fileSystemService;
        _validationService = validationService;
        _markdownService = markdownService;
        _undoService = undoService;
    }

    public abstract Task SaveMarkdownFile();

    public abstract void SwitchView();

    partial void OnEditorTextChanged(string value)
    {
        _undoService.SetCurrentStateReference(EditorText);
    }

    public void Undo()
    {
        try
        {
            EditorText = _undoService.Undo();
        } catch (Exception e)
        {
            Console.WriteLine(e);
        }
    }

    public abstract void Dispose();
}
