<template>
	<div class="filterTextDialogRoot" role="dialog" aria-labelledby="filterTextTitle" aria-describedby="filterTextDesc">
		<div class="titleBar">
			<div id="filterTextTitle" class="title" role="alert">Message as the Filter Engine Sees It</div>
		</div>
		<div class="dialogBody">
			<div id="filterTextDesc" class="description">
				<p v-if="isHtml">This is an HTML message. Filter conditions on the <b>Message</b> field are tested against its text, with the markup removed, exactly as shown below.</p>
				<p v-else>Filter conditions on the <b>Message</b> field are tested against this text, exactly as shown below.</p>
				<p>
					Whitespace is marked with
					<span class="legend"><span class="ws sp"> </span> space</span>
					<span class="legend"><span class="ws tab">	</span> tab</span>
					<span class="legend"><span class="ws nl"></span> line break</span>
					<span class="legend"><span class="ws special" data-label="?"></span> other invisible character</span>.
					The markers are not part of the text, so you can copy text from here and paste it straight into a filter condition.
				</p>
				<p class="hint">Matching is not case-sensitive. A Query box holds a single line, so to match across a line break, check <b>Regex</b> and use <code>\n</code>.</p>
				<p class="hint" v-if="isHtml">Advanced Search is different: it matches the raw HTML source of the message, not this text.</p>
			</div>
			<div class="textView" ref="textView" tabindex="0" v-html="visualizedHtml"></div>
			<div class="stats">{{text.length}} characters, {{lineCount}} line{{lineCount === 1 ? "" : "s"}}</div>
			<div class="buttons">
				<div class="dialogButton copyButton" tabindex="0" @click="copyAll" @keydown.space.enter.prevent="copyAll">
					Copy All
				</div>
				<div ref="closeBtn" class="dialogButton closeButton" tabindex="0" @click="DefaultClose" @keydown.space.enter.prevent="DefaultClose">
					Close
				</div>
			</div>
		</div>
	</div>
</template>

<script>
	import { CopyToClipboard } from 'appRoot/scripts/Util';

	/**
	 * Invisible or easily-confused characters which are marked individually, with a name for the tooltip.
	 * Ordinary spaces, tabs, and line breaks are handled separately.
	 */
	const specialChars = {
		"\r": "CR",
		"\u00A0": "NBSP",
		"\u00AD": "SHY",
		"\u1680": "OGHAM SPACE",
		"\u180E": "MVS",
		"\u2000": "EN QUAD",
		"\u2001": "EM QUAD",
		"\u2002": "EN SPACE",
		"\u2003": "EM SPACE",
		"\u2004": "3/EM SPACE",
		"\u2005": "4/EM SPACE",
		"\u2006": "6/EM SPACE",
		"\u2007": "FIGURE SPACE",
		"\u2008": "PUNCT SPACE",
		"\u2009": "THIN SPACE",
		"\u200A": "HAIR SPACE",
		"\u200B": "ZWSP",
		"\u200C": "ZWNJ",
		"\u200D": "ZWJ",
		"\u200E": "LRM",
		"\u200F": "RLM",
		"\u2028": "LSEP",
		"\u2029": "PSEP",
		"\u202F": "NNBSP",
		"\u205F": "MMSP",
		"\u2060": "WJ",
		"\u3000": "IDEO SPACE",
		"\uFEFF": "BOM"
	};
	const tokenizer = /( +)|(\t)|(\n)|([\r\u00A0\u00AD\u1680\u180E\u2000-\u200F\u2028\u2029\u202F\u205F\u2060\u3000\uFEFF])|([^ \t\n\r\u00A0\u00AD\u1680\u180E\u2000-\u200F\u2028\u2029\u202F\u205F\u2060\u3000\uFEFF]+)/g;

	function EscapeHtml(str)
	{
		return str.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
	}

	export default {
		props:
		{
			text: {
				type: String,
				default: ""
			},
			isHtml: {
				type: Boolean,
				default: false
			}
		},
		computed:
		{
			/**
			 * The text as HTML in which every whitespace character is still present (so it is what gets copied), wrapped
			 * in an element that draws a marker for it.  Markers are drawn with backgrounds and CSS-generated content,
			 * which browsers do not include when copying a selection.
			 */
			visualizedHtml()
			{
				let html = [];
				let m;
				tokenizer.lastIndex = 0;
				while ((m = tokenizer.exec(this.text)) !== null)
				{
					if (m[1])
						html.push('<span class="ws sp" title="' + m[1].length + ' space' + (m[1].length === 1 ? '' : 's') + '">' + m[1] + '</span>');
					else if (m[2])
						html.push('<span class="ws tab" title="tab">\t</span>');
					else if (m[3])
						html.push('<span class="ws nl" title="line break"></span>\n');
					else if (m[4])
					{
						let code = "U+" + m[4].charCodeAt(0).toString(16).toUpperCase().padStart(4, "0");
						let label = specialChars[m[4]] || code;
						html.push('<span class="ws special" data-label="' + label + '" title="' + code + ' ' + label + '">' + m[4] + '</span>');
					}
					else
						html.push(EscapeHtml(m[5]));
				}
				html.push('<span class="ws eot" title="end of message"></span>');
				return html.join("");
			},
			lineCount()
			{
				return this.text.split("\n").length;
			}
		},
		methods:
		{
			SetFocus()
			{
				if (this.$refs.textView)
					this.$refs.textView.focus();
			},
			DefaultClose()
			{
				this.$emit("close");
			},
			copyAll()
			{
				CopyToClipboard(this.text);
				toaster.success("Copied " + this.text.length + " characters");
			}
		}
	}
</script>

<style scoped>
	.filterTextDialogRoot
	{
		width: 900px;
		max-width: 100%;
		background-color: #FFFFFF;
	}

	.titleBar
	{
		background-color: #FFFFFF;
		padding: 8px 14px;
		box-sizing: border-box;
	}

	.title
	{
		text-align: center;
		color: black;
		font-weight: bold;
		font-size: 16pt;
	}

	.dialogBody
	{
		padding: 0px 5px 0px 5px;
	}

	.description
	{
		margin: 0px 10px;
		font-size: 14px;
	}

		.description p
		{
			margin: 0px 0px 8px 0px;
		}

	.hint
	{
		color: #666666;
	}

	.legend
	{
		white-space: pre;
		margin-right: 8px;
	}

		.legend .ws
		{
			font-family: Consolas, "Courier New", monospace;
		}

	.textView
	{
		margin: 4px 10px 0px 10px;
		padding: 6px 8px;
		border: 1px solid #AAAAAA;
		border-radius: 3px;
		background-color: #FAFAFA;
		max-height: 55vh;
		overflow: auto;
		font-family: Consolas, "Courier New", monospace;
		font-size: 14px;
		line-height: 1.5;
		white-space: pre-wrap;
		word-break: break-all;
		tab-size: 4;
		-moz-tab-size: 4;
		user-select: text;
	}

	.stats
	{
		margin: 2px 10px 0px 10px;
		font-size: 12px;
		color: #777777;
		text-align: right;
	}

	.buttons
	{
		display: flex;
	}

	.dialogButton
	{
		display: inline-block;
		cursor: pointer;
		font-weight: bold;
		font-size: 12pt;
		box-sizing: border-box;
		position: relative;
		padding: 12px 5px;
		flex: 1 0 auto;
		text-align: center;
	}

		.dialogButton:hover
		{
			background-color: rgba(0,0,0,0.05);
		}

	.copyButton
	{
		color: #2A6FB0;
	}

	.closeButton
	{
		color: #4A9E42;
		border-left: 1px solid #DDDDDD;
	}
</style>
<!-- Whitespace markers.  Not scoped, because the marked-up text is inserted with v-html.  Every marker is drawn
	 either as a background or as ::before content, neither of which is included when the user copies text. -->
<style>
	.filterTextDialogRoot .ws
	{
		position: relative;
	}

	/* A dot in the middle of each space.  Spaces in a monospace font are 1ch wide, so one dot is drawn per space. */
	.filterTextDialogRoot .ws.sp
	{
		background-image: radial-gradient(circle, #D04040 0px, #D04040 1.5px, transparent 2px);
		background-size: 1ch 100%;
		background-repeat: repeat-x;
		background-position: 0px 50%;
		background-color: rgba(208, 64, 64, 0.06);
	}

	.filterTextDialogRoot .ws.tab
	{
		background-color: rgba(64, 96, 208, 0.10);
	}

		.filterTextDialogRoot .ws.tab::before
		{
			content: "\2192";
			position: absolute;
			left: 0px;
			top: 0px;
			color: #4060D0;
			pointer-events: none;
		}

	.filterTextDialogRoot .ws.nl::before
	{
		content: "\21B5";
		color: #30A030;
		padding-left: 1px;
	}

	.filterTextDialogRoot .ws.special
	{
		outline: 1px dashed #C08000;
		background-color: rgba(255, 192, 0, 0.18);
	}

		.filterTextDialogRoot .ws.special::before
		{
			content: attr(data-label);
			font-size: 9px;
			line-height: 1;
			color: #A06000;
			vertical-align: super;
		}

	.filterTextDialogRoot .ws.eot::before
	{
		content: "\220E";
		color: #BBBBBB;
		padding-left: 1px;
	}
</style>
