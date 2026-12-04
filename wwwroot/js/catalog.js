(() => {
    const catalogSearch = document.getElementById('catalogSearch');
    const catalogCategory = document.getElementById('categoryFilter');
    const manufacturer = document.getElementById('manufacturerFilter');
    const marketSearch = document.getElementById('marketSearch');
    const marketCategory = document.getElementById('marketCategory');

    const catalogGrid = document.getElementById('catalogGrid');
    if (catalogGrid) {
        const searchUrl = catalogGrid.dataset.searchUrl;
        const count = document.getElementById('catalogCount');
        const error = document.getElementById('catalogError');
        let request;
        let debounce;

        const element = (tag, className, text) => {
            const node = document.createElement(tag);
            if (className) node.className = className;
            if (text !== undefined) node.textContent = text;
            return node;
        };

        const render = items => {
            catalogGrid.replaceChildren();
            if (!items.length) {
                const emptyColumn = element('div', 'col-12');
                emptyColumn.append(element('div', 'empty-state', 'No catalog records match those filters. Try another search.'));
                catalogGrid.append(emptyColumn);
            }

            items.forEach(item => {
                const column = element('div', 'col-md-6 col-lg-4 catalog-item');
                const article = element('article', 'catalog-card');
                const image = element('img');
                image.src = item.imagePath;
                image.alt = `Illustration for ${item.name}`;
                const body = element('div', 'catalog-card-body');
                body.append(element('span', 'category-label', item.category));
                body.append(element('h2', '', item.name));
                body.append(element('p', '', `${item.manufacturer} · ${item.category}`));
                body.append(element('p', '', item.description));
                const actions = element('div', 'card-actions');
                const detailsLink = element('a', 'btn btn-outline-navy', 'View information');
                detailsLink.href = item.detailsUrl;
                actions.append(detailsLink);
                body.append(actions);
                article.append(image, body);
                column.append(article);
                catalogGrid.append(column);
            });

            count.textContent = `${items.length} catalog record${items.length === 1 ? '' : 's'} shown`;
        };

        const search = async () => {
            request?.abort();
            request = new AbortController();
            const parameters = new URLSearchParams();
            if (catalogSearch.value.trim()) parameters.set('term', catalogSearch.value.trim());
            if (catalogCategory.value) parameters.set('category', catalogCategory.value);
            if (manufacturer.value) parameters.set('manufacturer', manufacturer.value);
            count.textContent = 'Searching catalog…';
            error.hidden = true;

            try {
                const response = await fetch(`${searchUrl}?${parameters}`, {
                    headers: { Accept: 'application/json' },
                    signal: request.signal
                });
                if (!response.headers.get('content-type')?.includes('application/json')) {
                    throw new Error('The catalog search could not be completed. Please try again.');
                }
                const result = await response.json();
                if (!response.ok) throw new Error(result.message || 'The catalog search could not be completed.');
                render(result);
            } catch (exception) {
                if (exception.name === 'AbortError') return;
                error.textContent = exception.message || 'The catalog search could not be completed. Please try again.';
                error.hidden = false;
                count.textContent = 'Search failed';
            }
        };

        catalogSearch.addEventListener('input', () => {
            clearTimeout(debounce);
            debounce = setTimeout(() => search(), 250);
        });
        catalogCategory.addEventListener('change', () => search());
        manufacturer.addEventListener('change', () => search());

        // Real-time catalog refresh via ASP.NET Core SignalR (non-sensitive updates only)
        if (typeof signalR !== 'undefined') {
            const liveNotice = document.getElementById('catalogLiveNotice');
            const catalogConnection = new signalR.HubConnectionBuilder()
                .withUrl('/hubs/catalog-updates')
                .withAutomaticReconnect([0, 3000, 10000])
                .configureLogging(signalR.LogLevel.Warning)
                .build();

            catalogConnection.on('CatalogChanged', payload => {
                if (liveNotice && payload?.weaponName) {
                    liveNotice.textContent = `Catalog updated live: "${payload.weaponName}" (${payload.category || 'Catalog'}) was ${(payload.action || 'updated').toLowerCase()}.`;
                    liveNotice.classList.remove('d-none');
                }
                search();
            });

            catalogConnection.start().catch(() => {
                // Silent fallback: manual search remains functional if real-time transport is unavailable
            });
        }
    }

    const filter = (items, search, category, empty) => {
        if (!items.length) return;
        const term = (search?.value || '').trim().toLowerCase();
        const selectedCategory = category?.value || '';
        let visible = 0;
        items.forEach(item => {
            const matches = (!term || `${item.dataset.name || ''} ${item.dataset.search || ''} ${item.dataset.manufacturer || ''} ${item.textContent}`.toLowerCase().includes(term))
                && (!selectedCategory || item.dataset.category === selectedCategory);
            item.classList.toggle('d-none', !matches);
            if (matches) visible++;
        });
        if (empty) empty.classList.toggle('d-none', visible !== 0);
    };

    const marketItems = [...document.querySelectorAll('.market-item')];
    [marketSearch, marketCategory].filter(Boolean).forEach(control => control.addEventListener('input', () => filter(marketItems, marketSearch, marketCategory, document.getElementById('marketEmpty'))));
    if (marketItems.length) filter(marketItems, marketSearch, marketCategory, document.getElementById('marketEmpty'));
})();
