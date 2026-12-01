package cn.excalibur.monitor.data

/** Fixed-capacity ring buffer for sparkline + min/avg/max accumulation. */
class SeriesBuffer(val capacity: Int) {

    private val data = FloatArray(capacity)
    private var start = 0
    private var count = 0

    val size: Int get() = count

    fun add(value: Float) {
        if (!value.isFinite()) return
        if (count < capacity) {
            data[(start + count) % capacity] = value
            count++
        } else {
            data[start] = value
            start = (start + 1) % capacity
        }
    }

    fun replace(values: List<Float>) {
        clear()
        val tail = if (values.size > capacity) values.subList(values.size - capacity, values.size) else values
        tail.forEach(::add)
    }

    fun clear() {
        start = 0
        count = 0
    }

    fun toArray(): FloatArray = FloatArray(count) { data[(start + it) % capacity] }

    fun stats(): SeriesStats? {
        if (count == 0) return null
        var min = Float.MAX_VALUE
        var max = -Float.MAX_VALUE
        var sum = 0.0
        var last = 0f
        for (i in 0 until count) {
            val v = data[(start + i) % capacity]
            if (v < min) min = v
            if (v > max) max = v
            sum += v
            last = v
        }
        return SeriesStats(min = min, avg = (sum / count).toFloat(), max = max, last = last, count = count)
    }
}

data class SeriesStats(
    val min: Float,
    val avg: Float,
    val max: Float,
    val last: Float,
    val count: Int,
)
