(() => {
    const root = document.getElementById("forecast-chart-root");
    if (!root) {
        return;
    }

    const sportSelect = document.getElementById("sport");
    const teamSelect = document.getElementById("teamId");
    const matchSelect = document.getElementById("matchId");
    const dateInput = document.getElementById("date");
    const status = document.getElementById("forecast-chart-status");
    const emptyState = document.getElementById("forecast-chart-empty");
    const chartContent = document.getElementById("forecast-chart-content");
    const charts = [
        { resultType: 1, color: "#dc3545" },
        { resultType: 0, color: "#0d6efd" },
        { resultType: -1, color: "#198754" }
    ];
    const svgs = [...root.querySelectorAll(".forecast-chart")];
    let optionRequestController;
    let chartRequestId = 0;

    function renderChart(svg, records, resultType, color) {
        const width = 720;
        const height = 300;
        const margin = { top: 16, right: 20, bottom: 36, left: 48 };
        const plotWidth = width - margin.left - margin.right;
        const plotHeight = height - margin.top - margin.bottom;
        const counts = Array(24).fill(0);

        for (const record of records) {
            if (record.resultType === resultType && record.hour >= 0 && record.hour < 24) {
                counts[record.hour] = record.count;
            }
        }

        const maxValue = Math.max(1, ...counts);
        const tickStep = Math.max(1, Math.ceil(maxValue / 4));
        const yMax = tickStep * 4;
        const x = hour => margin.left + hour * plotWidth / 23;
        const y = count => margin.top + plotHeight - count * plotHeight / yMax;

        svg.replaceChildren();

        for (let tick = 0; tick <= yMax; tick += tickStep) {
            const tickY = y(tick);
            svg.append(makeSvgElement("line", {
                x1: margin.left,
                y1: tickY,
                x2: width - margin.right,
                y2: tickY,
                stroke: "#dee2e6"
            }));
            svg.append(makeSvgElement("text", {
                x: margin.left - 10,
                y: tickY + 4,
                "text-anchor": "end",
                fill: "#6c757d",
                "font-size": 12
            }, String(tick)));
        }

        svg.append(makeSvgElement("line", {
            x1: margin.left,
            y1: margin.top,
            x2: margin.left,
            y2: height - margin.bottom,
            stroke: "#6c757d"
        }));
        svg.append(makeSvgElement("line", {
            x1: margin.left,
            y1: height - margin.bottom,
            x2: width - margin.right,
            y2: height - margin.bottom,
            stroke: "#6c757d"
        }));

        [0, 6, 12, 18, 23].forEach(hour => {
            svg.append(makeSvgElement("text", {
                x: x(hour),
                y: height - 10,
                "text-anchor": "middle",
                fill: "#6c757d",
                "font-size": 12
            }, String(hour).padStart(2, "0")));
        });

        const points = counts.map((count, hour) => `${x(hour)},${y(count)}`).join(" ");
        svg.append(makeSvgElement("polyline", {
            points,
            fill: "none",
            stroke: color,
            "stroke-width": 3,
            "stroke-linejoin": "round",
            "stroke-linecap": "round"
        }));
        counts.forEach((count, hour) => {
            svg.append(makeSvgElement("circle", {
                cx: x(hour),
                cy: y(count),
                r: 2.5,
                fill: color
            }));
        });
    }

    function makeSvgElement(name, attributes, text) {
        const element = document.createElementNS("http://www.w3.org/2000/svg", name);
        for (const [attribute, value] of Object.entries(attributes)) {
            element.setAttribute(attribute, value);
        }
        if (text !== undefined) {
            element.textContent = text;
        }
        return element;
    }

    function render(records) {
        charts.forEach((chart, index) =>
            renderChart(svgs[index], records, chart.resultType, chart.color));
    }

    function setOptions(select, placeholder, options) {
        select.replaceChildren(new Option(placeholder, ""));
        for (const option of options) {
            select.add(new Option(option.text, option.value));
        }
    }

    async function getJson(url, signal) {
        const response = await fetch(url, { signal });
        if (!response.ok) {
            throw new Error(`Request failed with HTTP ${response.status}.`);
        }
        return response.json();
    }

    async function loadOptions(url, select, placeholder, enabled) {
        optionRequestController?.abort();
        optionRequestController = new AbortController();
        select.disabled = true;
        try {
            const options = await getJson(url, optionRequestController.signal);
            setOptions(select, placeholder, options);
            select.disabled = !enabled;
        } catch (error) {
            if (error.name === "AbortError") {
                return;
            }
            select.disabled = !enabled;
            status.textContent = "Could not load filter options. Please try again.";
            console.error(error);
        }
    }

    function isLiveSelection() {
        return dateInput.value === new Date().toISOString().slice(0, 10);
    }

    function setChartState(hasMatch) {
        emptyState.classList.toggle("d-none", hasMatch);
        chartContent.classList.toggle("d-none", !hasMatch);
    }

    async function refreshCharts(quiet = false) {
        const matchId = Number(matchSelect.value);
        const requestId = ++chartRequestId;
        if (!matchId) {
            setChartState(false);
            status.textContent = "";
            return;
        }

        setChartState(true);
        if (!quiet) { status.textContent = "Loading forecasts…"; }
        const query = new URLSearchParams({ matchId: String(matchId), date: dateInput.value });
        try {
            const records = await getJson(`${root.dataset.dataUrl}?${query}`);
            if (requestId !== chartRequestId) {
                return;
            }
            render(records);
            status.textContent = isLiveSelection() ? "Refreshing every five seconds." : "Past date: charts are static.";
        } catch (error) {
            if (requestId !== chartRequestId) {
                return;
            }
            status.textContent = "Could not load forecast charts. Please try again.";
            console.error(error);
        }
    }

    sportSelect.addEventListener("change", async () => {
        teamSelect.value = "";
        setOptions(teamSelect, "Select a team", []);
        teamSelect.disabled = true;
        matchSelect.value = "";
        setOptions(matchSelect, "Select a match", []);
        matchSelect.disabled = true;
        void refreshCharts();
        if (!sportSelect.value) {
            return;
        }

        const query = new URLSearchParams({ sport: sportSelect.value });
        await loadOptions(`${root.dataset.teamsUrl}?${query}`, teamSelect, "Select a team", true);
    });

    teamSelect.addEventListener("change", async () => {
        matchSelect.value = "";
        setOptions(matchSelect, "Select a match", []);
        matchSelect.disabled = !teamSelect.value;
        void refreshCharts();
        if (!teamSelect.value) {
            return;
        }

        const query = new URLSearchParams({
            sport: sportSelect.value,
            teamId: teamSelect.value
        });
        await loadOptions(`${root.dataset.matchesUrl}?${query}`, matchSelect, "Select a match", true);
    });

    matchSelect.addEventListener("change", () => {
        void refreshCharts();
    });

    dateInput.addEventListener("change", () => {
        if (!dateInput.value) {
            dateInput.value = new Date().toISOString().slice(0, 10);
        }
        void refreshCharts();
    });

    const initialData = JSON.parse(document.getElementById("forecast-chart-data").textContent);
    if (matchSelect.value) {
        setChartState(true);
        render(initialData);
        status.textContent = isLiveSelection()
            ? "Refreshing every five seconds."
            : "Past date: charts are static.";
    } else {
        setChartState(false);
    }
    async function pollLatestForecasts() {
        if (matchSelect.value && isLiveSelection() && !document.hidden) {
            await refreshCharts(true);
        }
        window.setTimeout(pollLatestForecasts, 5000);
    }

    window.setTimeout(pollLatestForecasts, 5000);
})();
