(function () {
    window.__uboResult = null;
    const base64 = (text) => {
        const bytes = new TextEncoder().encode(text);
        let binary = '';
        for (let i = 0; i < bytes.length; i += 0x8000)
            binary += String.fromCharCode.apply(null, bytes.subarray(i, i + 0x8000));
        return btoa(binary);
    };
    import(new URL('/js/resources/scriptlets.js', location.href).href).then((module) => {
        const resources = module.builtinScriptlets.map((s) => {
            const resource = {
                name: s.name,
                aliases: s.aliases ?? [],
                kind: { mime: 'application/javascript' },
                content: base64(s.fn.toString()),
                dependencies: s.dependencies ?? [],
            };
            if (s.requiresTrust === true) resource.permission = 1;
            return resource;
        });
        window.__uboResult = JSON.stringify(resources);
    }).catch((error) => {
        window.__uboResult = 'error:' + (error && error.name ? error.name : 'unknown');
    });
    return 'started';
})()
