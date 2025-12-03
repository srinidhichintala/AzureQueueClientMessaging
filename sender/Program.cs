using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Azure.Storage.Queues;
using Azure.Storage.Queues.Models;

namespace Sender
{
    class Program
    {
        private static string connectionString = "CONNECTION_STRING_AZURE_STORAGE";
        private static string queueName = "messagequeue";
        
        static async Task Main(string[] args)
        {
            Console.WriteLine("Message Sender Console App");
            Console.WriteLine("==========================");
            
            // Get queue name if provided
            if (args.Length > 0)
            {
                queueName = args[0];
            }
            
            Console.WriteLine($"Queue Name: {queueName}");
            
            // Interactive mode
            while (true)
            {
                Console.WriteLine("\nOptions:");
                Console.WriteLine("1. Send single message from file (Manual Base64)");
                Console.WriteLine("2. Send multiple messages from file (Manual Base64)");
                Console.WriteLine("3. Send single message with SDK Auto-Base64");
                Console.WriteLine("4. Clear queue completely");
                Console.WriteLine("5. Show queue status");
                Console.WriteLine("6. Exit");
                Console.Write("Choose option (1-6): ");
                
                var choice = Console.ReadLine();
                
                switch (choice)
                {
                    case "1":
                        await SendSingleMessageFromFile();
                        break;
                    case "2":
                        await SendMultipleMessagesFromFile();
                        break;
                    case "3":
                        await SendSingleMessageSDKBase64();
                        break;
                    case "4":
                        await ClearQueue();
                        break;
                    case "5":
                        await ShowQueueStatus();
                        break;
                    case "6":
                        Console.WriteLine("Exiting...");
                        return;
                    default:
                        Console.WriteLine("Invalid option. Please try again.");
                        break;
                }
            }
        }
        
        // NEW: Clear queue function
        static async Task ClearQueue()
        {
            try
            {
                Console.WriteLine("Clearing queue...");
                
                // Create queue client
                var queueClient = new QueueClient(connectionString, queueName);
                
                // Clear all messages
                await queueClient.ClearMessagesAsync();
                
                Console.WriteLine("✓ Queue cleared successfully!");
                Console.WriteLine("  All messages have been deleted from the queue.");
                
                // Show updated status
                await ShowQueueStatus();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Error clearing queue: {ex.Message}");
            }
        }
        
        // NEW: Show queue status
        static async Task ShowQueueStatus()
        {
            try
            {
                Console.WriteLine("\n--- Queue Status ---");
                
                // Create queue client
                var queueClient = new QueueClient(connectionString, queueName);
                
                // Get queue properties
                var properties = await queueClient.GetPropertiesAsync();
                Console.WriteLine($"Queue Name: {queueName}");
                Console.WriteLine($"Message Count: {properties.Value.ApproximateMessagesCount}");
                
                if (properties.Value.ApproximateMessagesCount > 0)
                {
                    Console.WriteLine("⚠️  Queue contains messages - consider clearing before testing");
                }
                else
                {
                    Console.WriteLine("✓ Queue is empty - ready for testing");
                }
                
                Console.WriteLine("--- End Status ---\n");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Error getting queue status: {ex.Message}");
            }
        }
        
        static async Task SendSingleMessageFromFile()
        {
            try
            {
                // Show queue status first
                await ShowQueueStatus();
                
                // Ask if user wants to clear queue first
                Console.Write("Clear queue before sending? (y/n): ");
                bool clearFirst = Console.ReadLine()?.ToLower().StartsWith("y") ?? false;
                
                if (clearFirst)
                {
                    await ClearQueue();
                }
                
                // Get file path from user
                Console.Write("Enter JSON file path: ");
                string? filePath = Console.ReadLine()?.Trim();
                
                if (string.IsNullOrEmpty(filePath))
                {
                    Console.WriteLine("File path cannot be empty.");
                    return;
                }
                
                // Check if file exists
                if (!File.Exists(filePath))
                {
                    Console.WriteLine($"File not found: {filePath}");
                    return;
                }
                
                // Read file content
                string fileContent = await File.ReadAllTextAsync(filePath);
                
                // Validate JSON
                if (!IsValidJson(fileContent))
                {
                    Console.WriteLine("Invalid JSON format in file.");
                    return;
                }
                
                // Ask for encoding type
                Console.Write("Send as base64 encoded? (y/n): ");
                bool isBase64 = Console.ReadLine()?.ToLower().StartsWith("y") ?? false;
                
                // Send the message
                await SendMessage(fileContent, isBase64, filePath);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error reading file: {ex.Message}");
            }
        }
        
        static async Task SendMultipleMessagesFromFile()
        {
            try
            {
                // Show queue status first
                await ShowQueueStatus();
                
                // Ask if user wants to clear queue first
                Console.Write("Clear queue before sending? (y/n): ");
                bool clearFirst = Console.ReadLine()?.ToLower().StartsWith("y") ?? false;
                
                if (clearFirst)
                {
                    await ClearQueue();
                }
                
                // Get file path from user
                Console.Write("Enter JSON file path: ");
                string? filePath = Console.ReadLine()?.Trim();
                
                if (string.IsNullOrEmpty(filePath))
                {
                    Console.WriteLine("File path cannot be empty.");
                    return;
                }
                
                // Check if file exists
                if (!File.Exists(filePath))
                {
                    Console.WriteLine($"File not found: {filePath}");
                    return;
                }
                
                // Read file content
                string fileContent = await File.ReadAllTextAsync(filePath);
                
                // Validate JSON
                if (!IsValidJson(fileContent))
                {
                    Console.WriteLine("Invalid JSON format in file.");
                    return;
                }
                
                // Get number of messages
                Console.Write("Enter number of messages to send: ");
                if (!int.TryParse(Console.ReadLine(), out int messageCount) || messageCount <= 0)
                {
                    Console.WriteLine("Invalid number format or count must be greater than 0.");
                    return;
                }
                
                Console.WriteLine($"Sending {messageCount} messages from file (50% base64, 50% normal)...");
                
                for (int i = 0; i < messageCount; i++)
                {
                    // 50% base64, 50% normal
                    bool isBase64 = i % 2 == 0;
                    
                    // Create modified content with index
                    string messageContent = ModifyJsonWithIndex(fileContent, i);
                    
                    await SendMessage(messageContent, isBase64, filePath, i + 1);
                    
                    // Small delay between messages
                    await Task.Delay(100);
                }
                
                Console.WriteLine($"Completed sending {messageCount} messages!");
                
                // Show final queue status
                await ShowQueueStatus();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error processing file: {ex.Message}");
            }
        }
        
        // SDK Auto-Base64 Encoding
        static async Task SendSingleMessageSDKBase64()
        {
            try
            {
                // Show queue status first
                await ShowQueueStatus();
                
                // Ask if user wants to clear queue first
                Console.Write("Clear queue before sending? (y/n): ");
                bool clearFirst = Console.ReadLine()?.ToLower().StartsWith("y") ?? false;
                
                if (clearFirst)
                {
                    await ClearQueue();
                }
                
                // Get file path from user
                Console.Write("Enter JSON file path: ");
                string? filePath = Console.ReadLine()?.Trim();
                
                if (string.IsNullOrEmpty(filePath))
                {
                    Console.WriteLine("File path cannot be empty.");
                    return;
                }
                
                // Check if file exists
                if (!File.Exists(filePath))
                {
                    Console.WriteLine($"File not found: {filePath}");
                    return;
                }
                
                // Read file content
                string fileContent = await File.ReadAllTextAsync(filePath);
                
                // Validate JSON
                if (!IsValidJson(fileContent))
                {
                    Console.WriteLine("Invalid JSON format in file.");
                    return;
                }
                
                Console.WriteLine("Sending message with SDK automatic Base64 encoding...");
                
                // Send the message using SDK Base64 encoding
                await SendMessageSDKEncoding(fileContent, filePath);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error reading file: {ex.Message}");
            }
        }
        
        static string ModifyJsonWithIndex(string originalJson, int index)
        {
            try
            {
                // Parse the JSON and add/modify an index field
                var jsonObject = JObject.Parse(originalJson);
                
                // Add or update index and timestamp
                jsonObject["messageIndex"] = index;
                jsonObject["timestamp"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
                jsonObject["generatedAt"] = DateTime.UtcNow;
                
                return jsonObject.ToString(Formatting.None);
            }
            catch
            {
                // If JSON manipulation fails, just return original with a simple suffix
                return originalJson.TrimEnd('}') + $", \"messageIndex\": {index}, \"timestamp\": \"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss.fffZ}\"}}";
            }
        }
        
        static bool IsValidJson(string jsonString)
        {
            try
            {
                JToken.Parse(jsonString);
                return true;
            }
            catch
            {
                return false;
            }
        }
        
        // EXISTING: Manual Base64 encoding function
        static async Task SendMessage(string message, bool encodeContent, string sourceFile, int messageNumber = 1)
        {
            try
            {
                // Create queue client with NO automatic encoding
                var queueClientOptions = new QueueClientOptions();
                queueClientOptions.MessageEncoding = QueueMessageEncoding.None;
                var queueClient = new QueueClient(connectionString, queueName, queueClientOptions);
                
                // Create queue if it doesn't exist
                await queueClient.CreateIfNotExistsAsync();
                
                // Prepare the content to send
                string contentToSend = message;
                if (encodeContent)
                {
                    var messageBytes = Encoding.UTF8.GetBytes(message);
                    contentToSend = Convert.ToBase64String(messageBytes);
                    Console.WriteLine($"[Message {messageNumber}] ✓ Manually encoded content as Base64");
                    Console.WriteLine($"  Original Length: {message.Length} characters");
                    Console.WriteLine($"  Base64 Length: {contentToSend.Length} characters");
                }
                else
                {
                    Console.WriteLine($"[Message {messageNumber}] Sending as normal JSON");
                    Console.WriteLine($"  Content Length: {contentToSend.Length} characters");
                }
                
                // Show content preview
                var previewLength = Math.Min(150, contentToSend.Length);
                Console.WriteLine($"  Content Preview: {contentToSend.Substring(0, previewLength)}{(contentToSend.Length > previewLength ? "..." : "")}");
                
                // Send the content to queue (no SDK encoding)
                var response = await queueClient.SendMessageAsync(contentToSend);
                
                Console.WriteLine($"  ✓ Message sent successfully ({(encodeContent ? "Manually Base64 encoded" : "Normal JSON")})");
                Console.WriteLine($"  MessageId: {response.Value.MessageId}");
                Console.WriteLine($"  Source File: {Path.GetFileName(sourceFile)}");
                Console.WriteLine($"  SDK Encoding: None (Manual control)");
                Console.WriteLine();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Message {messageNumber}] ✗ Error sending message: {ex.Message}");
            }
        }
        
        // SDK automatic Base64 encoding function
        static async Task SendMessageSDKEncoding(string message, string sourceFile)
        {
            try
            {
                // Create queue client with AUTOMATIC Base64 encoding
                var queueClientOptions = new QueueClientOptions();
                queueClientOptions.MessageEncoding = QueueMessageEncoding.Base64;
                var queueClient = new QueueClient(connectionString, queueName, queueClientOptions);
                
                // Create queue if it doesn't exist
                await queueClient.CreateIfNotExistsAsync();
                
                Console.WriteLine("✓ Using SDK automatic Base64 encoding");
                Console.WriteLine($"  Original Content Length: {message.Length} characters");
                
                // Show content preview
                var previewLength = Math.Min(150, message.Length);
                Console.WriteLine($"  Content Preview: {message.Substring(0, previewLength)}{(message.Length > previewLength ? "..." : "")}");
                
                // Send the content to queue (SDK will automatically Base64 encode if needed)
                var response = await queueClient.SendMessageAsync(message);
                
                Console.WriteLine($"  ✓ Message sent successfully with SDK auto-encoding");
                Console.WriteLine($"  MessageId: {response.Value.MessageId}");
                Console.WriteLine($"  Source File: {Path.GetFileName(sourceFile)}");
                Console.WriteLine($"  SDK Encoding: Base64 (Automatic)");
                Console.WriteLine("  Note: SDK will encode/decode automatically based on content");
                Console.WriteLine();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Error sending message with SDK encoding: {ex.Message}");
            }
        }
    }
}
