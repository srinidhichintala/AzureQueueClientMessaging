using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Azure.Storage.Queues;
using Azure.Storage.Queues.Models;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Receiver
{
    public class QueueProcessor
    {
        private readonly string _connectionString;
        private readonly string _queueName = "messagequeue";
        private readonly QueueClient _queueClient;
        private readonly BlobServiceClient _blobServiceClient;
        private readonly string _containerName = "messages";
        private readonly ILogger<QueueProcessor> _logger;
        private readonly CancellationTokenSource _cancellationTokenSource;
        private readonly bool _useBase64Encoding;

        public QueueProcessor(IConfiguration configuration, ILogger<QueueProcessor> logger, bool useBase64Encoding)
        {
            _connectionString = configuration.GetConnectionString("AzureStorage") ?? throw new ArgumentNullException("AzureStorage connection string not found");
            _useBase64Encoding = useBase64Encoding;
            
            // Create QueueClient with appropriate encoding
            var queueClientOptions = new QueueClientOptions();
            queueClientOptions.MessageEncoding = useBase64Encoding ? QueueMessageEncoding.Base64 : QueueMessageEncoding.None;
            
            _queueClient = new QueueClient(_connectionString, _queueName, queueClientOptions);
            _blobServiceClient = new BlobServiceClient(_connectionString);
            _logger = logger;
            _cancellationTokenSource = new CancellationTokenSource();
        }

        public async Task StartAsync()
        {
            _logger.LogInformation("Starting Queue Processor...");
            _logger.LogInformation($"Using {(_useBase64Encoding ? "SDK automatic Base64 handling" : "manual Base64 detection")}");
            
            // Ensure queue exists
            await _queueClient.CreateIfNotExistsAsync();
            _logger.LogInformation($"Queue '{_queueName}' is ready");

            // Ensure blob container exists
            var containerClient = _blobServiceClient.GetBlobContainerClient(_containerName);
            await containerClient.CreateIfNotExistsAsync();
            _logger.LogInformation($"Blob container '{_containerName}' is ready");

            // Start processing messages
            _ = Task.Run(() => ProcessMessagesAsync(_cancellationTokenSource.Token));
            
            _logger.LogInformation("Queue Processor started. Press 'q' to quit.");
            
            // Wait for user input to quit
            while (true)
            {
                var key = Console.ReadKey(true);
                if (key.KeyChar == 'q' || key.KeyChar == 'Q')
                {
                    _logger.LogInformation("Shutting down Queue Processor...");
                    _cancellationTokenSource.Cancel();
                    break;
                }
            }
        }

        private (string content, bool wasBase64, string method) GetMessageContent(QueueMessage message)
        {
            string bodyText = message.MessageText;
            
            if (_useBase64Encoding)
            {
                // SDK Mode: Azure SDK automatically handles Base64 decoding
                // If we get here, the SDK has already decoded any Base64 content
                _logger.LogInformation("SDK Mode: Content already processed by Azure SDK");
                
                // Check if the content looks like it was originally Base64 encoded
                // (This is heuristic since SDK has already decoded it)
                try
                {
                    JToken.Parse(bodyText);
                    _logger.LogInformation("✓ Content is valid JSON");
                    return (bodyText, false, "SDK-AutoDecoded-JSON");
                }
                catch
                {
                    _logger.LogInformation("Content is not JSON, likely was Base64 encoded");
                    return (bodyText, true, "SDK-AutoDecoded-Text");
                }
            }
            else
            {
                // Manual Mode: We handle Base64 detection ourselves
                _logger.LogInformation("Manual Mode: Detecting Base64 encoding ourselves");
                
                // Try 1: Check if it's valid JSON (structured content)
                try
                {
                    _logger.LogInformation("Trying to parse as JSON content");
                    JToken.Parse(bodyText);
                    _logger.LogInformation("✓ Content is valid JSON - treating as normal content");
                    return (bodyText, false, "Manual-JSON");
                }
                catch
                {
                    _logger.LogInformation("Not valid JSON, trying Base64 decode");
                }
                
                // Try 2: Base64 decode
                try
                {
                    _logger.LogInformation("Trying Base64 decode");
                    byte[] data = Convert.FromBase64String(bodyText);
                    string decoded = Encoding.UTF8.GetString(data);
                    _logger.LogInformation("✓ Base64 decode successful");
                    return (decoded, true, "Manual-Base64Decoded");
                }
                catch (Exception ex)
                {
                    _logger.LogInformation($"Base64 decode failed: {ex.Message}");
                    _logger.LogInformation("Treating as plain text content");
                    return (bodyText, false, "Manual-PlainText");
                }
            }
        }

        private async Task ProcessMessagesAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Started polling for messages...");
            
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    // Receive message from queue
                    var response = await _queueClient.ReceiveMessageAsync(TimeSpan.FromSeconds(30), cancellationToken);
                    
                    if (response.Value != null)
                    {
                        var queueMessage = response.Value;
                        await ProcessSingleMessage(queueMessage);
                    }
                    else
                    {
                        // No messages available, wait a bit before polling again
                        await Task.Delay(1000, cancellationToken);
                    }
                }
                catch (OperationCanceledException)
                {
                    _logger.LogInformation("Message processing cancelled");
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while processing messages");
                    await Task.Delay(5000, cancellationToken); // Wait before retrying
                }
            }
        }

        private async Task ProcessSingleMessage(QueueMessage queueMessage)
        {
            try
            {
                _logger.LogInformation($"Processing message: {queueMessage.MessageId}");
                
                // Parse the message content based on the chosen method
                var (content, wasBase64, method) = GetMessageContent(queueMessage);
                
                // Create a simple message wrapper for processing
                var messageWrapper = new MessageWrapper
                {
                    Content = content,
                    MessageId = Guid.NewGuid().ToString(),
                    Timestamp = DateTime.UtcNow
                };

                // Log message details
                _logger.LogInformation($"Message Details:");
                _logger.LogInformation($"  Queue MessageId: {queueMessage.MessageId}");
                _logger.LogInformation($"  Processing MessageId: {messageWrapper.MessageId}");
                _logger.LogInformation($"  Timestamp: {messageWrapper.Timestamp}");
                _logger.LogInformation($"  Detection Method: {method}");
                _logger.LogInformation($"  Was Base64 Encoded: {wasBase64}");
                _logger.LogInformation($"  Content Length: {content.Length} characters");
                
                // Log content preview
                var previewLength = Math.Min(200, content.Length);
                _logger.LogInformation($"  Content Preview: {content.Substring(0, previewLength)}...");

                // Upload message to blob storage
                await UploadToAzureStorage(messageWrapper, wasBase64, method);

                // Delete message from queue after successful processing
                await _queueClient.DeleteMessageAsync(queueMessage.MessageId, queueMessage.PopReceipt);
                
                _logger.LogInformation($"Successfully processed and deleted message {queueMessage.MessageId}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error processing message {queueMessage.MessageId}: {ex.Message}");
                
                // Delete problematic message to avoid infinite processing
                try
                {
                    await _queueClient.DeleteMessageAsync(queueMessage.MessageId, queueMessage.PopReceipt);
                    _logger.LogWarning($"Deleted problematic message {queueMessage.MessageId}");
                }
                catch (Exception deleteEx)
                {
                    _logger.LogError(deleteEx, $"Failed to delete problematic message {queueMessage.MessageId}");
                }
            }
        }

        private async Task UploadToAzureStorage(MessageWrapper messageWrapper, bool wasBase64, string method)
        {
            try
            {
                var containerClient = _blobServiceClient.GetBlobContainerClient(_containerName);
                
                // Create a unique blob name with method indicator
                var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
                var methodPrefix = _useBase64Encoding ? "SDK" : "Manual";
                var blobName = $"{methodPrefix}_message_{messageWrapper.MessageId}_{timestamp}.json";
                
                var blobClient = containerClient.GetBlobClient(blobName);
                
                // Create the full message content to upload
                var fullMessage = new
                {
                    MessageId = messageWrapper.MessageId,
                    Timestamp = messageWrapper.Timestamp,
                    ProcessingMode = _useBase64Encoding ? "SDK-AutoBase64" : "Manual-Detection",
                    DetectionMethod = method,
                    WasBase64Encoded = wasBase64,
                    DecodedContent = messageWrapper.Content,
                    ProcessedAt = DateTime.UtcNow,
                    BlobName = blobName
                };
                
                var jsonContent = JsonConvert.SerializeObject(fullMessage, Formatting.Indented);
                var contentBytes = Encoding.UTF8.GetBytes(jsonContent);
                
                using (var stream = new MemoryStream(contentBytes))
                {
                    await blobClient.UploadAsync(stream, overwrite: true);
                }
                
                _logger.LogInformation($"Uploaded message to blob storage: {blobName}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to upload message {messageWrapper.MessageId} to blob storage: {ex.Message}");
                throw;
            }
        }
    }

    public class MessageWrapper
    {
        public string? Content { get; set; }
        public DateTime Timestamp { get; set; }
        public string? MessageId { get; set; }
    }
}
