using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Receiver;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("Azure Queue Message Receiver");
        Console.WriteLine("============================");

        // Get user choice for Base64 handling
        Console.WriteLine("\nChoose Base64 handling method:");
        Console.WriteLine("  'base64' - Use SDK automatic Base64 handling (QueueMessageEncoding.Base64)");
        Console.WriteLine("  'no'     - Use manual detection (QueueMessageEncoding.None)");
        Console.Write("\nEnter your choice (base64/no): ");
        
        string? choice = Console.ReadLine()?.ToLower().Trim();
        bool useBase64Encoding = choice == "base64";
        
        if (choice != "base64" && choice != "no")
        {
            Console.WriteLine("Invalid choice. Defaulting to 'no' (manual detection)");
            useBase64Encoding = false;
        }

        Console.WriteLine($"\nUsing {(useBase64Encoding ? "SDK automatic Base64 handling" : "manual Base64 detection")}");
        Console.WriteLine();

        // Build configuration
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

        // Setup logging
        using var loggerFactory = LoggerFactory.Create(builder =>
            builder
                .AddConsole()
                .SetMinimumLevel(LogLevel.Information)
        );

        var logger = loggerFactory.CreateLogger<QueueProcessor>();

        // Create and start the queue processor with the user's choice
        var queueProcessor = new QueueProcessor(configuration, logger, useBase64Encoding);
        await queueProcessor.StartAsync();

        Console.WriteLine("Receiver application stopped.");
    }
}