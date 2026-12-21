window.appealFocus = function () {
    requestAnimationFrame(function () {
        const panel = document.getElementById("appeal-panel");
        if (!panel) return;
        panel.tabIndex = -1;
        panel.focus({preventScroll: true});
        panel.scrollIntoView({block: "center"});
    });
};
