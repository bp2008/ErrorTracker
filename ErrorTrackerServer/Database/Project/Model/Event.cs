using BPUtil;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ErrorTrackerServer.Database.Project.Model
{
	/// <summary>
	/// Represents one Event.  Do not deserialize untrusted data directly to this, as the Tag keys will not have been validated.
	/// </summary>
	public class Event
	{
		/// <summary>
		/// Auto-incremented unique identifier for the event.
		/// </summary>
		public long EventId { get; set; }
		/// <summary>
		/// The hash value for this event. Events sharing the same Hash are strongly related to each other.
		/// </summary>
		public string HashValue { get; set; }
		/// <summary>
		/// ID of the folder this event is in.
		/// </summary>
		public int FolderId { get; set; }
		/// <summary>
		/// Type of event.
		/// </summary>
		[JsonConverter(typeof(StringEnumConverter))]
		public EventType EventType { get; set; }
		/// <summary>
		/// A string describing the type of event, to be used as a subtitle and a search filter.  E.g. So you can list "Info" events with SubType "AppStart".
		/// </summary>
		public string SubType { get; set; }
		/// <summary>
		/// The main body of the event. Describes what happened to cause the event.
		/// </summary>
		public string Message { get; set; }
		/// <summary>
		/// <para>If true, <see cref="Message"/> is an HTML fragment instead of plain text.</para>
		/// <para><see cref="Message"/> is stored in the database exactly as it was submitted; it is only sanitized
		/// on its way out to the web interface (see <see cref="HtmlMessageSanitizer"/>).  This way, changes to the
		/// server's sanitizer configuration also apply to events which were submitted previously.</para>
		/// </summary>
		public bool MessageHtml { get; set; }
		/// <summary>
		/// A timestamp indicating the date and time of this event, in milliseconds since the unix epoch. (assigned by the Error Tracker Client)
		/// </summary>
		public long Date { get; set; }
		/// <summary>
		/// RGB color value associated with this event.
		/// </summary>
		[JsonConverter(typeof(HexStringJsonConverter), 3)]
		public uint Color { get; set; } = 0xEBEBEB;
		/// <summary>
		/// Tags associated with the event.
		/// Keys must be non-null and contain at least one alphanumeric character.
		/// Keys must not exactly match any of the reserved Key values "EventType", "SubType", "Message", "Date", "Folder", "Color".
		/// </summary>
		[JsonProperty("Tags")]
		private Dictionary<string, Tag> _tags;
		/// <summary>
		/// The number of events which share this Event's HashValue (includes this event).
		/// Should be less than 1 only if this field has not been populated.
		/// This value is not persisted in the database and must be recomputed when retrieving full event records.
		/// </summary>
		public long MatchingEvents;
		/// <summary>
		/// Array of filters that have applied their actions to this event.  This field should be null if the FilterApplied table has not been queried.
		/// </summary>
		public FilterAppliedRecord[] FiltersApplied;
		/// <summary>
		/// <para>A plain-text rendition of <see cref="Message"/>, for use where markup can't be rendered (window titles, notifications, etc).</para>
		/// <para>This field is only populated when <see cref="MessageHtml"/> is true and the event is on its way out to a client.  It is not persisted in the database.</para>
		/// <para>Declared as a field rather than a property so that PetaPoco does not treat it as a database column.</para>
		/// </summary>
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string MessageText;
		/// <summary>
		/// <para>The leading characters of <see cref="Message"/> as they are stored in the database, before sanitization.
		/// This is what a "Message" search condition has to be built from, since that is what the database contains.</para>
		/// <para>Populated alongside <see cref="MessageText"/>, and likewise not persisted in the database.</para>
		/// <para>The length matches the number of characters <see cref="ComputeHash"/> considers, so events sharing a
		/// HashValue also share this string.</para>
		/// </summary>
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string MessageSearchPrefix;
		/// <summary>
		/// <para>The message as filter conditions see it (see <see cref="GetMessageForFilters"/>), so the web interface can show it to a user who is writing a filter.</para>
		/// <para>Populated alongside <see cref="MessageText"/>, and likewise not persisted in the database.</para>
		/// </summary>
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string MessageFilterText;

		// Cache for GetMessageForFilters, because a filter run may evaluate many Message conditions against the same event.
		private string filterTextCacheSource;
		private string filterTextCache;
		/// <summary>
		/// <para>Returns the message as filter conditions on the "Message" field see it.</para>
		/// <para>For a plain-text message, this is <see cref="Message"/> itself.  For an HTML message, it is the text the
		/// user would see in the rendered message, without markup (see <see cref="HtmlMessageSanitizer.ToFilterText"/>).</para>
		/// </summary>
		public string GetMessageForFilters()
		{
			if (!MessageHtml)
				return Message;
			if (filterTextCache == null || !ReferenceEquals(filterTextCacheSource, Message))
			{
				filterTextCache = HtmlMessageSanitizer.ToFilterText(Message);
				filterTextCacheSource = Message;
			}
			return filterTextCache;
		}

		public override string ToString()
		{
			return EventType + ": " + SubType + ": " + Message;
		}

		/// <summary>
		/// Sets a tag. (not thread-safe)
		/// </summary>
		/// <param name="Key">
		/// <para>Key string.</para>
		/// <para>Must be non-null and contain at least one alphanumeric character.</para>
		/// <para>Must not exactly match any of the reserved Key values "EventType", "SubType", "Message", "Date", "Folder", "Color".</para>
		/// <para>If any of these rules is violated, the Key string will be changed automatically.</para>
		/// </param>
		/// <param name="Value">Value of the tag. Certain special characters such as NULL characters in the value will be replaced for readability.</param>
		public void SetTag(string Key, string Value)
		{
			if (_tags == null)
				_tags = new Dictionary<string, Tag>();
			Key = Tag.ValidateTagKey(Key);
			Value = StringUtil.VisualizeSpecialCharacters(Value);
			_tags[Key.ToLower()] = new Tag(Key, Value);
		}

		/// <summary>
		/// Gets the value of the specified tag, returning true if successful. (not thread-safe)
		/// </summary>
		/// <param name="Key">Key of the tag to retrieve. Not case-sensitive.</param>
		/// <param name="Value">Value of the tag, if the tag exists.</param>
		/// <returns></returns>
		public bool TryGetTag(string Key, out string Value)
		{
			if (_tags != null)
			{
				Key = Tag.ValidateTagKey(Key);
				if (_tags.TryGetValue(Key.ToLower(), out Tag t))
				{
					Value = t.Value;
					return true;
				}
			}
			Value = null;
			return false;
		}
		/// <summary>
		/// Tries to remove the specified tag, returning true if successful. (not thread-safe)
		/// </summary>
		/// <param name="key">Key of the tag to remove. Not case-sensitive.</param>
		/// <returns></returns>
		public bool TryRemoveTag(string Key)
		{
			if (_tags == null)
				return false;
			Key = Tag.ValidateTagKey(Key);
			return _tags.Remove(Key.ToLower());
		}
		/// <summary>
		/// Builds a list of Tag instances from the tags in this event.  The tags will have their EventId fields pre-populated to match this event, but the TagId fields may be unset. (not thread-safe)
		/// </summary>
		/// <returns></returns>
		public List<Tag> GetAllTags()
		{
			if (_tags == null)
				return new List<Tag>(0);
			List<Tag> allTags = _tags.Values.ToList();
			foreach (Tag t in allTags)
				t.EventId = this.EventId;
			return allTags;
		}
		public int GetTagCount()
		{
			if (_tags == null)
				return 0;
			return this._tags.Count;
		}

		/// <summary>
		/// Clears the tags collection. (not thread-safe)
		/// </summary>
		public void ClearTags()
		{
			_tags?.Clear();
		}

		/// <summary>
		/// The number of leading characters of <see cref="Message"/> which are included in the event's hash value.
		/// </summary>
		public const int messageChars = 250;
		/// <summary>
		/// <para>Computes the base64 encoded (without padding) MD5 hash value of this event, which is always 22 characters long.  Sets it as the value of the <see cref="HashValue" /> property.</para>
		/// <para>Returns true if the value of the Hash property changed as a result of calling this method.</para>
		/// <para>Only some of the event data is included in the hash so that similar events can be identified by sharing the hash value.</para>
		/// <para>If the hashing implementation or hashed data ever changes, the database version should be incremented and during the migration all Events should have their Hash properties recomputed.
		/// There is also a feature in the client app (EventDetails.vue) where the app generates an advanced search query to find matching events using the same logic as this hashing function here.</para>
		/// </summary>
		/// <returns></returns>
		public bool ComputeHash()
		{
			string strToHash = ((int)EventType).ToString() + "\n"
				+ SubType + "\n"
				+ (Message == null || Message.Length <= messageChars ? Message : Message.Substring(0, messageChars));
			byte[] md5 = Hash.GetMD5Bytes(strToHash);
			string base64 = Convert.ToBase64String(md5);
			base64 = base64.Substring(0, 22);
			if (HashValue != base64)
			{
				HashValue = base64;
				return true;
			}
			return false;
		}
	}

	/// <summary>
	/// Event type enum. If you add a new enum value here, please also add it to the database function EventTypeToString and rebuild the full-text index that uses the function.
	/// </summary>
	public enum EventType : byte
	{
		/// <summary>
		/// For events that indicate an error occurred.
		/// </summary>
		Error = 0,
		/// <summary>
		/// For events that do not indicate an error.  Such as "Application Started".
		/// </summary>
		Info = 1,
		/// <summary>
		/// For events intended to log information for debugging purposes.  E.g. Logging the state of an application during a specific point in execution.
		/// </summary>
		Debug = 2
	}
	public class EventsInFolderCount
	{
		public int FolderId { get; set; }
		public uint Count { get; set; }
	}
	public class EventWithCustomTagValue : Event
	{
		public string CTag { get; set; }
	}
	public class EventWithTags : Event
	{
		public string TagsJson
		{
			set
			{
				Dictionary<string, string> dict = JsonConvert.DeserializeObject<Dictionary<string, string>>(value);
				foreach (KeyValuePair<string, string> tag in dict)
				{
					SetTag(tag.Key, tag.Value);
				}
			}
		}
	}
	public class EventWithTagsAndCustomTagValue : EventWithCustomTagValue
	{
		public string TagsJson
		{
			set
			{
				Dictionary<string, string> dict = JsonConvert.DeserializeObject<Dictionary<string, string>>(value);
				foreach (KeyValuePair<string, string> tag in dict)
				{
					SetTag(tag.Key, tag.Value);
				}
			}
		}
	}
}
