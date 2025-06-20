using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;

namespace ABXExchangeClient
{

	class Program
	{
		private const string ServerHost = "localhost";
		private const int ServerPort = 3000;
		private const int PacketSize = 17; // 4 + 1 + 4 + 4 + 4 bytes

		static void Main(string[] args)
		{
			try
			{
				Console.WriteLine("ABX Exchange Client Starting...");

				// First pass - get all packets
				var initialPackets = RequestAllPackets();
				var allPackets = new Dictionary<int, TickerData>();
				var missingSequences = new List<int>();

				// Store initial packets and find missing sequences
				int maxSequence = 0;
				foreach (var packet in initialPackets)
				{
					allPackets[packet.PacketSequence] = packet;
					if (packet.PacketSequence > maxSequence)
					{
						maxSequence = packet.PacketSequence;
					}
				}

				// Find missing sequences
				for (int i = 1; i <= maxSequence; i++)
				{
					if (!allPackets.ContainsKey(i))
					{
						missingSequences.Add(i);
					}
				}

				Console.WriteLine($"Found {missingSequences.Count} missing sequences");

				// Second pass - request missing packets
				foreach (var seq in missingSequences)
				{
					try
					{
						var missingPacket = RequestResendPacket(seq);
						if (missingPacket != null)
						{
							allPackets[missingPacket.PacketSequence] = missingPacket;
							Console.WriteLine($"Recovered missing packet #{missingPacket.PacketSequence}");
						}
					}
					catch (Exception ex)
					{
						Console.WriteLine($"Error recovering packet #{seq}: {ex.Message}");
					}
				}

				// Prepare final sorted list
				var finalData = new List<TickerData>();
				for (int i = 1; i <= maxSequence; i++)
				{
					if (allPackets.TryGetValue(i, out var packet))
					{
						finalData.Add(packet);
					}
					else
					{
						Console.WriteLine($"Warning: Still missing packet #{i} after recovery attempts");
					}
				}

				// Generate JSON output
				string jsonOutput = JsonSerializer.Serialize(finalData, new JsonSerializerOptions
				{
					WriteIndented = true,
					PropertyNamingPolicy = JsonNamingPolicy.CamelCase
				});

				string outputPath = Path.Combine(Directory.GetCurrentDirectory(), "output.json");
				File.WriteAllText(outputPath, jsonOutput);

				Console.WriteLine($"Successfully generated output with {finalData.Count} packets");
				Console.WriteLine($"Output saved to: {outputPath}");
			}
			catch (Exception ex)
			{
				Console.WriteLine($"Error: {ex.Message}");
			}
		}

		private static List<TickerData> RequestAllPackets()
		{
			var packets = new List<TickerData>();

			using (var client = new TcpClient(ServerHost, ServerPort))
			using (var stream = client.GetStream())
			{
				Console.WriteLine("[DEBUG] Sending request...");
				byte[] request = new byte[] { 1 }; // CallType = 1 (Stream All)
				stream.Write(request, 0, request.Length);

				byte[] buffer = new byte[PacketSize];
				int bytesRead;

				// Wait for data with a 5-second timeout
				DateTime startTime = DateTime.Now;
				while (!stream.DataAvailable && (DateTime.Now - startTime).TotalSeconds < 5)
				{
					Thread.Sleep(100); // Avoid CPU spin
				}

				if (!stream.DataAvailable)
				{
					Console.WriteLine("[ERROR] No data from server after 5 seconds!");
					return packets; // Returns empty list
				}

				// Read all available data
				while ((bytesRead = stream.Read(buffer, 0, buffer.Length)) > 0)
				{
					Console.WriteLine($"[DEBUG] Received {bytesRead} bytes: {BitConverter.ToString(buffer, 0, bytesRead)}");

					if (bytesRead == PacketSize)
					{
						try
						{
							var packet = ParsePacket(buffer);
							packets.Add(packet);
							Console.WriteLine($"Parsed packet #{packet.PacketSequence}");
						}
						catch (Exception ex)
						{
							Console.WriteLine($"[ERROR] Failed to parse packet: {ex.Message}");
						}
					}
				}
			}

			return packets;
		}

		private static TickerData RequestResendPacket(int sequenceNumber)
		{
			using (var client = new TcpClient(ServerHost, ServerPort))
			using (var stream = client.GetStream())
			{
				// Send "Resend Packet" request (callType = 2) with sequence number
				byte[] request = new byte[] { 2, (byte)sequenceNumber };
				stream.Write(request, 0, request.Length);

				// Read the response packet
				byte[] buffer = new byte[PacketSize];
				int bytesRead = stream.Read(buffer, 0, buffer.Length);

				if (bytesRead == PacketSize)
				{
					return ParsePacket(buffer);
				}
			}

			return null;
		}

		private static TickerData ParsePacket(byte[] data)
		{
			if (data.Length < PacketSize)
				throw new ArgumentException("Packet too small");

			return new TickerData
			{
				Symbol = Encoding.ASCII.GetString(data, 0, 4), // 4-byte ASCII
				BuySellIndicator = (char)data[4], // 1-byte ASCII char
				Quantity = BitConverter.ToInt32(ConvertEndian(data, 5, 4), 0), // Big Endian
				Price = BitConverter.ToInt32(ConvertEndian(data, 9, 4), 0), // Big Endian
				PacketSequence = BitConverter.ToInt32(ConvertEndian(data, 13, 4), 0) // Big Endian
			};
		}

		private static byte[] ConvertEndian(byte[] source, int offset, int count)
		{
			// For Big Endian to Little Endian conversion (on Little Endian systems)
			if (BitConverter.IsLittleEndian)
			{
				var slice = new byte[count];
				Array.Copy(source, offset, slice, 0, count);
				Array.Reverse(slice);
				return slice;
			}
			else
			{
				var slice = new byte[count];
				Array.Copy(source, offset, slice, 0, count);
				return slice;
			}
		}
	}
}
