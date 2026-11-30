using System;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Tachylite.Core.Models;
using Tachylite.Core.Services;
using Tachylite.Factories;
using Tachylite.Models;
using Tachylite.ViewModels;

namespace Tachylite;

public static class ServiceCollectionExtensions
{
    public static void AddCommonServices(this IServiceCollection collection)
    {
        collection.AddTransient<IValidationService, ValidationService>();
        collection.AddTransient<IUndoService, UndoService>();
        collection.AddTransient<IDiceRollerService, DiceRollerService>();
        collection.AddSingleton<IPdfService, PdfService>();
        collection.AddTransient<DiceRollerViewModel>();
        collection.AddTransient<HomeViewModel>();
        collection.AddTransient<NewChestViewModel>();

        collection.AddSingleton<Func<string, EditorViewModel>>(serviceProvider =>
            path => ActivatorUtilities.CreateInstance<EditorViewModel>(serviceProvider, path));

        collection.AddSingleton<Func<string, MarkdownEditorViewModel>>(serviceProvider =>
            path => ActivatorUtilities.CreateInstance<MarkdownFileEditorViewModel>(serviceProvider, path));

        collection.AddSingleton<Func<Action<string>, string, PdfBreakoutModel, MarkdownEditorViewModel>>(serviceProvider =>
            (saveField, fieldContent, breakoutModel) => ActivatorUtilities.CreateInstance<MarkdownBreakoutEditorViewModel>(serviceProvider, saveField, fieldContent, breakoutModel));

        // Modified by OpenCode Big Pickle: breakouts need the grouped EditorViewModel callbacks.
        collection.AddSingleton<Func<string, string, Func<Action<string>, string, PdfBreakoutModel, MarkdownEditorViewModel>, PdfEditorCallbacks, PdfEditorViewModel>>(serviceProvider =>
            (path, chestPath, markdownBreakoutEditorViewModelFactory, callbacks) => ActivatorUtilities.CreateInstance<PdfEditorViewModel>(
                serviceProvider,
                path,
                chestPath,
                markdownBreakoutEditorViewModelFactory,
                callbacks,
                PdfPageBackgroundImageType.Bitmap));

        collection.AddSingleton<Func<HomeWindowViewModel>>(serviceProvider =>
            () => serviceProvider.GetRequiredService<HomeWindowViewModel>());

        collection.AddSingleton<EditorViewModelFactory>();
        collection.AddTransient<HomeWindowViewModel>();
    }
}
