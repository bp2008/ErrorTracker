/**
 * Scrolls a container vertically while something is being dragged (HTML5 drag and drop) near its top or bottom edge.
 *
 * Browsers have a built-in version of this, but its activation zone is only a few pixels tall and it scrolls slowly.
 * Here the zone is large, and the speed increases steeply as the pointer approaches the edge, so the user can creep
 * along slowly or cover a long distance quickly.  Holding the pointer a short distance beyond the edge (e.g. over
 * the page header) scrolls at full speed.
 */
export default class DragAutoScroll
{
	/**
	 * @param {Element} element The element being dragged within.  The element that actually scrolls is found at the start of each drag: it is this element or its nearest scrollable ancestor (or the page itself).
	 * @param {Object} options Optional settings.
	 * @param {Boolean} options.alwaysOn If true, any drag over the element scrolls it, and start()/stop() need not be called.  If false (default), scrolling happens only between calls to start() and stop().
	 */
	constructor(element, options)
	{
		this.element = element;
		this.options = Object.assign({
			alwaysOn: false,
			/** The activation zone at each edge is this fraction of the scrolling area's visible height... */
			edgeFraction: 0.22,
			/** ...but no smaller than this, in pixels... */
			minEdgeSize: 50,
			/** ...and no larger than this, in pixels. */
			maxEdgeSize: 160,
			/** Speed (pixels per second) at the inner boundary of the zone. */
			minSpeed: 40,
			/** Speed (pixels per second) at the edge and beyond it. */
			maxSpeed: 4500,
			/** Higher values make the speed stay low through more of the zone and then rise more sharply near the edge. */
			acceleration: 3
		}, options);

		this.active = false;
		this.scroller = null;
		this.pointer = null; // { x, y, time } from the most recent dragover event
		this.frameHandle = null;
		this.lastFrameTime = 0;
		this.pendingScroll = 0; // Fractional pixels not yet applied (scrollTop may only accept whole pixels).

		this.onDragOver = this.onDragOver.bind(this);
		this.onDragEnd = this.onDragEnd.bind(this);
		this.onFrame = this.onFrame.bind(this);

		// Capture phase, so the position is seen even if a handler further down stops propagation.
		document.addEventListener("dragover", this.onDragOver, true);
		document.addEventListener("dragend", this.onDragEnd, true);
		document.addEventListener("drop", this.onDragEnd, true);
	}
	/**
	 * Enables scrolling for the current drag operation (not needed if the alwaysOn option was set).
	 */
	start()
	{
		this.active = true;
		this.scroller = null;
	}
	/**
	 * Stops scrolling until start() is called again (not needed if the alwaysOn option was set).
	 */
	stop()
	{
		this.active = false;
		this.endScrolling();
	}
	/**
	 * Removes all event listeners.  Call this when the element is destroyed.
	 */
	destroy()
	{
		this.stop();
		document.removeEventListener("dragover", this.onDragOver, true);
		document.removeEventListener("dragend", this.onDragEnd, true);
		document.removeEventListener("drop", this.onDragEnd, true);
		this.element = null;
	}
	onDragOver(e)
	{
		if (!this.element || (!this.active && !this.options.alwaysOn))
			return;
		this.pointer = { x: e.clientX, y: e.clientY, time: performance.now() };
		if (!this.scroller)
			this.scroller = FindScrollingElement(this.element);
		if (this.frameHandle === null && this.getSpeed() !== 0)
		{
			this.lastFrameTime = performance.now();
			this.pendingScroll = 0;
			this.frameHandle = requestAnimationFrame(this.onFrame);
		}
	}
	onDragEnd(e)
	{
		if (this.options.alwaysOn)
			this.endScrolling();
		else
			this.stop();
	}
	endScrolling()
	{
		if (this.frameHandle !== null)
			cancelAnimationFrame(this.frameHandle);
		this.frameHandle = null;
		this.pointer = null;
		this.scroller = null;
	}
	onFrame(now)
	{
		this.frameHandle = null;
		// Browsers keep firing dragover while the pointer is held still during a drag.  If they stop, the drag has
		// ended or left the window without telling us, so scrolling stops.
		if (!this.pointer || !this.scroller || now - this.pointer.time > 400)
		{
			this.endScrolling();
			return;
		}
		let speed = this.getSpeed();
		if (speed === 0)
		{
			this.endScrolling();
			return;
		}
		let elapsed = Math.min(100, Math.max(0, now - this.lastFrameTime)); // Long gaps (e.g. a background tab) don't cause a jump.
		this.lastFrameTime = now;
		this.pendingScroll += speed * elapsed / 1000;
		let whole = this.pendingScroll > 0 ? Math.floor(this.pendingScroll) : Math.ceil(this.pendingScroll);
		if (whole !== 0)
		{
			let before = this.scroller.scrollTop;
			this.scroller.scrollTop = before + whole;
			let moved = this.scroller.scrollTop - before;
			this.pendingScroll -= whole;
			if (moved === 0)
				this.pendingScroll = 0; // Reached the end; don't build up a backlog.
		}
		this.frameHandle = requestAnimationFrame(this.onFrame);
	}
	/**
	 * Returns the scrolling speed in pixels per second for the current pointer position (negative scrolls up), or 0.
	 */
	getSpeed()
	{
		if (!this.pointer || !this.scroller)
			return 0;
		let rect = GetVisibleRect(this.scroller);
		if (rect.height <= 0)
			return 0;
		let { x, y } = this.pointer;
		if (x < rect.left || x > rect.right)
			return 0;

		let o = this.options;
		// The zones may not overlap, or a short container would scroll in both directions at once.
		let edgeSize = Math.min(rect.height / 2, Math.max(o.minEdgeSize, Math.min(o.maxEdgeSize, rect.height * o.edgeFraction)));
		// Full speed continues for one zone's height beyond the edge, so that overshooting the edge doesn't stop
		// scrolling.  Further away than that, the pointer is probably over something unrelated.
		if (y < rect.top - edgeSize || y > rect.bottom + edgeSize)
			return 0;
		let direction, depth; // depth is 0 at the inner boundary of the zone and 1 at the edge.
		if (y < rect.top + edgeSize)
		{
			if (this.scroller.scrollTop <= 0)
				return 0;
			direction = -1;
			depth = (rect.top + edgeSize - y) / edgeSize;
		}
		else if (y > rect.bottom - edgeSize)
		{
			if (this.scroller.scrollTop + this.scroller.clientHeight >= this.scroller.scrollHeight)
				return 0;
			direction = 1;
			depth = (y - (rect.bottom - edgeSize)) / edgeSize;
		}
		else
			return 0;
		depth = Math.min(1, depth);
		return direction * (o.minSpeed + (o.maxSpeed - o.minSpeed) * Math.pow(depth, o.acceleration));
	}
}
/**
 * Returns the element that scrolls [element]'s content vertically: [element] itself or its nearest ancestor which
 * can scroll, or failing that, the page.
 * @param {Element} element An element.
 */
function FindScrollingElement(element)
{
	for (let el = element; el && el !== document.body && el !== document.documentElement; el = el.parentElement)
	{
		let overflowY = window.getComputedStyle(el).overflowY;
		if ((overflowY === "auto" || overflowY === "scroll" || overflowY === "overlay") && el.scrollHeight > el.clientHeight)
			return el;
	}
	return document.scrollingElement || document.documentElement;
}
/**
 * Returns the on-screen rectangle within which [scroller]'s content is visible, in client coordinates.
 * @param {Element} scroller A scrolling element.
 */
function GetVisibleRect(scroller)
{
	if (scroller === document.scrollingElement || scroller === document.documentElement || scroller === document.body)
		return { left: 0, top: 0, right: window.innerWidth, bottom: window.innerHeight, height: window.innerHeight };
	let r = scroller.getBoundingClientRect();
	// Exclude the borders and the horizontal scrollbar, which are not part of the area the content shows in.
	let top = r.top + scroller.clientTop;
	let bottom = top + scroller.clientHeight;
	// Clip to the window, in case the scrolling element extends beyond it.
	top = Math.max(top, 0);
	bottom = Math.min(bottom, window.innerHeight);
	return { left: r.left, top, right: r.right, bottom, height: bottom - top };
}
