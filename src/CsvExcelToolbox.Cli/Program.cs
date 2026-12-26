using System.Text;
using CsvExcelToolbox.Core.Presets;

namespace CsvExcelToolbox.Cli;

internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            // The messages have characters that the older code pages of the Windows console do not have.
            Console.OutputEncoding = new UTF8Encoding(false);
        }
        catch (IOException)
        {
            // No console: the messages are written in the encoding of the system.
        }

        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            // The first Ctrl+C stops tidily, so that no temporary files are left. The second one ends the program.
            e.Cancel = !cancellation.IsCancellationRequested;
            cancellation.Cancel();
        };
        return Tool.Run(args, Console.Out, Console.Error, AppFolder.Presets(AppFolder.Default), cancellation.Token);
    }
}
