using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace ABXExchangeClient
{

	public class TickerData
	{
		[JsonPropertyName("symbol")]
		public string Symbol { get; set; }

		[JsonPropertyName("buySellIndicator")]
		public char BuySellIndicator { get; set; }

		[JsonPropertyName("quantity")]
		public int Quantity { get; set; }

		[JsonPropertyName("price")]
		public int Price { get; set; }

		[JsonPropertyName("packetSequence")]
		public int PacketSequence { get; set; }
	}

	public class PacketHeader
	{
		public string Symbol { get; set; }
		public char BuySellIndicator { get; set; }
		public int Quantity { get; set; }
		public int Price { get; set; }
		public int PacketSequence { get; set; }
	}
}
