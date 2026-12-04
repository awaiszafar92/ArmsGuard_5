(() => {
    if (!document.body.classList.contains('admin-body') || typeof signalR === 'undefined') return;

    const statusBadge = document.getElementById('signalrStatusBadge');
    const statusText = document.getElementById('signalrStatusText');
    const presenceCountEl = document.getElementById('signalrAdminCount');
    const feedList = document.getElementById('liveActivityFeed');
    const feedEmpty = document.getElementById('liveActivityEmpty');
    const toastContainer = document.getElementById('adminToastContainer');

    const setStatus = (state, text) => {
        if (!statusBadge || !statusText) return;
        statusBadge.classList.remove('text-bg-success', 'text-bg-warning', 'text-bg-danger', 'text-bg-secondary');
        if (state === 'connected') statusBadge.classList.add('text-bg-success');
        else if (state === 'reconnecting') statusBadge.classList.add('text-bg-warning');
        else if (state === 'error') statusBadge.classList.add('text-bg-danger');
        else statusBadge.classList.add('text-bg-secondary');
        statusText.textContent = text;
    };

    const formatTime = iso => {
        try {
            return new Date(iso).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', second: '2-digit' });
        } catch {
            return 'Just now';
        }
    };

    const updateKpi = (key, value) => {
        if (value === undefined || value === null) return;
        document.querySelectorAll(`[data-kpi="${key}"]`).forEach(node => {
            node.textContent = String(value);
        });
    };

    const updateNotificationBell = payload => {
        const bellBadge = document.getElementById('adminNotifBadge');
        const bellHeader = document.getElementById('adminNotifHeader');
        if (typeof payload.pendingCount === 'number') {
            if (bellBadge) {
                bellBadge.textContent = String(payload.pendingCount);
                bellBadge.classList.toggle('d-none', payload.pendingCount <= 0);
            }
            if (bellHeader) {
                bellHeader.textContent = `${payload.pendingCount} Pending ${payload.pendingCount === 1 ? 'Enquiry' : 'Enquiries'}`;
            }
            updateKpi('pending-enquiries', payload.pendingCount);
        }

        if (payload.eventType === 'EnquiryCreated') {
            const list = document.getElementById('adminNotifList');
            if (list) {
                const emptyNode = list.querySelector('[data-notif-empty]');
                if (emptyNode) emptyNode.remove();
                const link = document.createElement('a');
                link.className = 'dropdown-item';
                link.href = `/Admin/Enquiries?status=${encodeURIComponent(payload.status || 'Submitted')}`;
                const icon = document.createElement('i');
                icon.className = 'bi bi-envelope-exclamation-fill me-2 text-warning';
                const title = document.createElement('span');
                title.className = 'fw-semibold';
                title.textContent = payload.itemName || 'Marketplace Enquiry';
                const sub = document.createElement('div');
                sub.className = 'small text-body-secondary';
                sub.textContent = `Live enquiry #${payload.enquiryId} · ${payload.status || 'Submitted'}`;
                link.append(icon, title, sub);
                list.prepend(link);
            }
        }
    };

    const appendFeedItem = payload => {
        if (!feedList) return;
        if (feedEmpty) feedEmpty.classList.add('d-none');

        const li = document.createElement('li');
        li.className = 'list-group-item d-flex justify-content-between align-items-start gap-2';

        const left = document.createElement('div');
        const badge = document.createElement('span');
        badge.className = `badge text-bg-${payload.severity || 'primary'} me-2`;
        badge.textContent = payload.title || 'Activity';
        const text = document.createElement('span');
        text.className = 'small';
        text.textContent = payload.message || '';
        left.append(badge, text);

        const time = document.createElement('small');
        time.className = 'text-body-secondary text-nowrap';
        time.textContent = formatTime(payload.timestampUtc);

        li.append(left, time);
        feedList.prepend(li);

        while (feedList.children.length > 10) {
            feedList.lastElementChild.remove();
        }
    };

    const showToast = payload => {
        if (!toastContainer || typeof bootstrap === 'undefined') return;
        const toastEl = document.createElement('div');
        toastEl.className = 'toast align-items-center border-0 shadow';
        toastEl.setAttribute('role', 'status');
        toastEl.setAttribute('aria-live', 'polite');

        const header = document.createElement('div');
        header.className = 'toast-header';
        const dot = document.createElement('span');
        dot.className = `rounded-circle me-2 bg-${payload.severity || 'primary'}`;
        dot.style.cssText = 'width:10px;height:10px;display:inline-block;';
        const title = document.createElement('strong');
        title.className = 'me-auto';
        title.textContent = payload.title || 'Live Update';
        const time = document.createElement('small');
        time.textContent = formatTime(payload.timestampUtc);
        const closeBtn = document.createElement('button');
        closeBtn.type = 'button';
        closeBtn.className = 'btn-close';
        closeBtn.setAttribute('data-bs-dismiss', 'toast');
        closeBtn.setAttribute('aria-label', 'Close');
        header.append(dot, title, time, closeBtn);

        const body = document.createElement('div');
        body.className = 'toast-body small';
        body.textContent = payload.message || '';

        toastEl.append(header, body);
        toastContainer.append(toastEl);

        const toast = bootstrap.Toast.getOrCreateInstance(toastEl, { delay: 6000 });
        toastEl.addEventListener('hidden.bs.toast', () => toastEl.remove());
        toast.show();
    };

    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/admin-activity')
        .withAutomaticReconnect([0, 2000, 5000, 10000])
        .configureLogging(signalR.LogLevel.Warning)
        .build();

    connection.on('AdminPresenceUpdated', data => {
        if (presenceCountEl && typeof data?.connectedAdmins === 'number') {
            presenceCountEl.textContent = String(data.connectedAdmins);
        }
    });

    connection.on('AdminActivity', payload => {
        if (!payload) return;
        if (typeof payload.totalWeapons === 'number') {
            updateKpi('weapons', payload.totalWeapons);
        }
        updateNotificationBell(payload);
        appendFeedItem(payload);
        showToast(payload);
    });

    connection.onreconnecting(() => setStatus('reconnecting', 'Reconnecting...'));
    connection.onreconnected(() => setStatus('connected', 'Live'));
    connection.onclose(() => setStatus('disconnected', 'Offline'));

    const start = async () => {
        try {
            await connection.start();
            setStatus('connected', 'Live');
        } catch {
            setStatus('error', 'Offline');
        }
    };

    start();
})();
