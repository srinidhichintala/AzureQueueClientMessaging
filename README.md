# Azure Storage Queue Messaging Test Setup

This project demonstrates Azure Storage Queue messaging with Base64 encoding support. It includes a **Sender** console application that sends JSON messages to an Azure Storage Queue, and a **Receiver** console application that processes messages from the queue and uploads them to Azure Blob Storage.

## Architecture Overview

```
JSON File → Sender (Console App) → Azure Storage Queue → Receiver (Console App) → Azure Blob Storage
```

### Components

1. **Sender**: Console application that reads JSON files and sends them to Azure Storage Queue
2. **Receiver**: Console application that processes messages from the queue and stores them in blob storage
3. **Azure Storage Queue**: Message queue with automatic Base64 encoding/decoding
4. **Azure Blob Storage**: Final storage destination for processed messages

## Prerequisites

- .NET 8.0 SDK
- Azure Storage Account
- Visual Studio Code or Visual Studio (optional)

## ⚙️ Setup Instructions

### Step 1: Create Azure Storage Account

1. Go to [Azure Portal](https://portal.azure.com)
2. Create a new Storage Account or use an existing one
3. Navigate to **Access Keys** section
4. Copy the **Connection String** from Key 1 or Key 2

### Step 2: Configure Connection Strings

#### For Sender:
Edit `sender/Program.cs` line 12 and replace the connection string:
```csharp
private static string connectionString = "YOUR_AZURE_STORAGE_CONNECTION_STRING_HERE";
```

#### For Receiver:
Edit `receiver/appsettings.json`:
```json
{
  "ConnectionStrings": {
    "AzureStorage": "YOUR_AZURE_STORAGE_CONNECTION_STRING_HERE"
  }
}
```

**Example Connection String Format:**
```
DefaultEndpointsProtocol=https;AccountName=yourstorageaccount;AccountKey=your+account+key==;EndpointSuffix=core.windows.net
```

### Step 3: Prepare Your JSON Test Data

Place your JSON file in the `sender` directory. The project includes a sample file `sample_acs_phase1_response.json`.

## 🚀 Running the Applications

### Option 1: Using Visual Studio Code Tasks

1. Open the workspace in VS Code
2. Use `Ctrl+Shift+P` → "Tasks: Run Task" → "Start Receiver"
3. Or manually run the commands below

### Option 2: Manual Command Line

#### Start the Receiver:
```powershell
cd receiver
dotnet run
```

#### Start the Sender:
```powershell
cd sender
dotnet run
```



### Sender Application

1. **Run the sender**: `dotnet run` in the `sender` directory
2. **Choose an option:**
   - **Option 1**: Send single message from file
   - **Option 2**: Send multiple messages from file  
   - **Option 3**: Exit

#### Single Message Mode:
```
Enter JSON file path: sample_acs_phase1_response.json
Send as base64 encoded? (y/n): y
```

#### Multiple Messages Mode:
```  
Enter JSON file path: sample_acs_phase1_response.json
Enter number of messages to send: 10
```
*(Automatically sends 50% as Base64 encoded, 50% as normal)*

### Receiver Application

1. **Run the receiver**: `dotnet run` in the `receiver` directory
2. **Choose encoding mode when prompted:**
   - **SDK Mode**: Let Azure SDK handle Base64 encoding/decoding automatically
   - **Manual Mode**: Handle Base64 detection manually

3. **Monitor the console**: Watch real-time message processing
4. **Stop the receiver**: Press 'q' to quit gracefully

##  Message Processing Flow

### Sender Process:
1. **Read JSON file** → Validate JSON format
2. **Create BinaryData** → Convert to UTF-8 bytes
3. **Send to Queue** → Azure SDK handles Base64 encoding automatically
4. **Log success** → Display message details

### Receiver Process:
1. **Poll Queue** → Receive messages (30-second visibility timeout)
2. **Decode Content** → Azure SDK handles Base64 decoding automatically  
3. **Process Message** → Extract and validate JSON content
4. **Upload to Blob** → Store in `messages` container with metadata
5. **Delete from Queue** → Remove processed message
6. **Log Results** → Display processing details

