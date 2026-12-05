(() => {
    const form = document.getElementById('json-stats-query');
    const sport = document.getElementById('Sport');
    const stat = document.getElementById('JsonStat');
    const status = document.getElementById('stat-status');
    const retry = document.getElementById('retry-stats');
    const comparison = document.getElementById('Comparison');
    const upperValue = document.getElementById('UpperValue');
    const upperField = document.getElementById('upper-value-field');
    const valueLabel = form.querySelector('label[for="Value"]');
    const from = document.getElementById('From');
    const through = document.getElementById('Through');
    const submit = form.querySelector('button[type="submit"]');
    let statRequest;

    function updateComparison() {
        const between = comparison.value === 'Between';
        valueLabel.textContent = between ? 'Lower value' : 'Value';
        upperField.hidden = !between;
        upperValue.disabled = !between;
        upperValue.required = between;
    }

    function validateDates() {
        const days = (through.valueAsNumber - from.valueAsNumber) / 86_400_000 + 1;
        const maxDays = Number(form.dataset.maxDays);
        let message = '';
        if (days < 1) {
            message = 'The end date must be on or after the start date.';
        } else if (days > maxDays) {
            message = `Choose a range of at most ${maxDays} days.`;
        }
        through.setCustomValidity(message);
    }

    async function loadStats() {
        statRequest?.abort();
        stat.replaceChildren(new Option('Select a statistic', ''));
        stat.disabled = true;
        submit.disabled = true;
        retry.hidden = true;
        status.textContent = '';
        if (!sport.value) {
            return;
        }

        const request = new AbortController();
        statRequest = request;
        status.textContent = 'Loading statistics…';
        const url = new URL(form.dataset.statsUrl, window.location.href);
        url.searchParams.set('sport', sport.value);

        try {
            const response = await fetch(url, {
                signal: request.signal,
                headers: { Accept: 'application/json' }
            });
            if (!response.ok) {
                throw new Error('Statistics could not be loaded.');
            }
            const options = await response.json();
            if (request.signal.aborted) {
                return;
            }
            stat.append(...options.map(item => new Option(item.displayJsonStat, item.jsonStat)));
            stat.disabled = options.length === 0;
            submit.disabled = options.length === 0;
            status.textContent = options.length ? '' : 'No statistics are available for this sport.';
        } catch {
            if (!request.signal.aborted) {
                status.textContent = 'Statistics could not be loaded.';
                retry.hidden = false;
            }
        }
    }

    sport.addEventListener('change', loadStats);
    retry.addEventListener('click', loadStats);
    comparison.addEventListener('change', updateComparison);
    from.addEventListener('input', validateDates);
    through.addEventListener('input', validateDates);
    updateComparison();
    validateDates();
    submit.disabled = stat.options.length <= 1;
})();
