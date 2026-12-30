/* Framework reconnect remains automatic. Never reload or replay form submissions automatically. */
(() => {
    const modal = document.getElementById('components-reconnect-modal');
    const workspace = document.getElementById('interactive-workspace');
    const title = document.getElementById('reconnect-title');
    const retry = document.getElementById('connection-retry');
    const error = document.getElementById('blazor-error-ui');
    const states = ['show', 'failed', 'rejected', 'hide'];
    let lastState = 'hide', previousFocus = null, retrying = false;
    const state = () => states.find(s => modal.classList.contains('components-reconnect-' + s)) || 'hide';
    const updateAccessibility = () => {
        const next = state();
        if (next === lastState) return;
        if (lastState === 'hide') previousFocus = document.activeElement;
        workspace.inert = next !== 'hide';
        if(next==='hide' && modal.open)modal.close();
        else if(next!=='hide' && !modal.open)modal.showModal();
        if (next === 'hide') {
            if (previousFocus?.isConnected) previousFocus.focus({preventScroll:true});
            previousFocus = null;
        } else if (next === 'failed') retry.focus({preventScroll:true});
        else title.focus({preventScroll:true});
        lastState = next;
    };
    modal.addEventListener('cancel',event=>event.preventDefault());
    const observer = new MutationObserver(updateAccessibility);
    observer.observe(modal, {attributes:true, attributeFilter:['class']});
    const show = next => {
        modal.classList.remove(...states.map(s => 'components-reconnect-' + s));
        modal.classList.add('components-reconnect-' + next);
    };
    retry.addEventListener('click', async () => {
        if (retrying || state() !== 'failed') return;
        retrying = true;
        retry.disabled = true;
        show('show');
        try {
            const connected = await Blazor.reconnect();
            show(connected ? 'hide' : 'rejected');
        } catch {
            show('failed');
        } finally {
            retrying = false;
            retry.disabled = false;
        }
    });
    // Framework retries first. After exhaustion, give a restored network one extra attempt.
    const offline = document.getElementById('network-offline');
    function refreshNetwork() {
        if (offline) offline.hidden = navigator.onLine;
    }
    window.addEventListener('offline', refreshNetwork);
    window.addEventListener('online', () => {
        refreshNetwork();
        if (state() === 'failed' && !retrying) retry.click();
    });
    refreshNetwork();
    document.querySelectorAll('[data-reload-confirm]').forEach(button => {
        button.addEventListener('click', () => {
            if (window.confirm('Tải lại sẽ bỏ nội dung chưa lưu. Bạn có muốn tiếp tục không?')) window.location.reload();
        });
    });
    Blazor.start({
        circuit: {
            configureSignalR: builder => builder.withServerTimeout(60000).withKeepAliveInterval(15000),
            reconnectionOptions: {maxRetries:20, retryIntervalMilliseconds:3000}
        }
    }).catch(() => { error.style.display = 'block'; console.warn('Blazor startup failed. Check the server Output.'); });
})();

